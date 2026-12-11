using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hollow.Server.Tests;

public sealed class ProfileTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Everyone_hears_about_a_new_display_name()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        await alice.OpenDirectAsync(bob);
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var me = await TestApi.ReadAsync<CurrentUserDto>(
            alice.Client.PatchAsJsonAsync("/users/me", new UpdateProfileRequest("  Alice A.  ")));

        Assert.Equal("Alice A.", me.DisplayName);
        Assert.Equal("Alice A.", (await bobSocket.ExpectAsync<UserDto>(GatewayEvents.UserUpdated)).DisplayName);
        Assert.Equal("Alice A.", (await aliceSocket.ExpectAsync<UserDto>(GatewayEvents.UserUpdated)).DisplayName);
        Assert.Contains((await bob.ListAsync())[0].Members, m => m.DisplayName == "Alice A.");
    }

    [Fact]
    public async Task New_users_get_the_least_used_avatar_color()
    {
        for (var i = 0; i < AccountRules.AvatarColors + 2; i++)
        {
            var before = await CountAvatarColorsAsync();

            using var user = await factory.CreateUserAsync();

            // The lowest of the least used colors.
            Assert.Equal(Array.IndexOf(before, before.Min()) + 1, user.Auth.User.AvatarColor);
        }
    }

    private Task<int[]> CountAvatarColorsAsync() => factory.WithDbAsync(async db =>
    {
        var used = await db.Users.GroupBy(u => u.AvatarColor).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        return Enumerable.Range(1, AccountRules.AvatarColors).Select(c => used.FirstOrDefault(u => u.Key == c)?.Count ?? 0).ToArray();
    });

    [Fact]
    public async Task Everyone_hears_about_a_new_avatar_color()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var me = await TestApi.ReadAsync<CurrentUserDto>(
            alice.Client.PutAsJsonAsync("/users/me/avatar-color", new SetAvatarColorRequest(3)));

        Assert.Equal(3, me.AvatarColor);
        var updated = await bobSocket.ExpectAsync<UserDto>(GatewayEvents.UserUpdated);
        Assert.Equal((alice.Id, 3), (updated.Id, updated.AvatarColor));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(AccountRules.AvatarColors + 1)]
    public async Task Avatar_colors_are_checked(int? color)
    {
        using var alice = await factory.CreateUserAsync();

        var response = await alice.Client.PutAsJsonAsync("/users/me/avatar-color", new SetAvatarColorRequest(color));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Display_names_cant_be_empty()
    {
        using var alice = await factory.CreateUserAsync();

        var response = await alice.Client.PatchAsJsonAsync("/users/me", new UpdateProfileRequest("   "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Everyone_hears_about_a_new_status()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(1);

        var me = await alice.SetStatusAsync(new SetStatusRequest(Availability.DoNotDisturb, "🎮", " Playing until 10 ", expiresAt));

        Assert.Equal(Availability.DoNotDisturb, me.Availability);
        Assert.Equal(("🎮", "Playing until 10"), (me.CustomStatus?.Emoji, me.CustomStatus?.Text));
        Assert.Equal(expiresAt, Assert.NotNull(me.CustomStatus?.ExpiresAt), TimeSpan.FromMilliseconds(1));
        var updated = await bobSocket.ExpectAsync<UserDto>(GatewayEvents.UserUpdated);
        Assert.Equal((alice.Id, Availability.DoNotDisturb, "🎮"), (updated.Id, updated.Availability, updated.CustomStatus?.Emoji));

        // Leaving out the emoji and text clears the custom status, and with it the expiry.
        me = await alice.SetStatusAsync(new SetStatusRequest(Availability.Away, null, "", expiresAt));
        Assert.Equal((Availability.Away, null), (me.Availability, me.CustomStatus));
    }

    [Theory]
    [InlineData("availability", """{"availability":"busy"}""")]
    [InlineData("emoji", """{"emoji":"ab"}""")]
    [InlineData("emoji", """{"emoji":"🎮🎮"}""")]
    [InlineData("expiresAt", """{"text":"Lunch","expiresAt":"2000-01-01T00:00:00Z"}""")]
    public async Task Statuses_are_checked(string field, string body)
    {
        using var alice = await factory.CreateUserAsync();

        using var content = new StringContent(body, new MediaTypeHeaderValue("application/json"));
        var response = await alice.Client.PutAsync(new Uri("/users/me/status", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        if (field != "availability")
        {
            // Unknown enum names fail while reading the body, under a JSON path instead of the field.
            Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Emoji_sequences_count_as_one_emoji()
    {
        using var alice = await factory.CreateUserAsync();

        var me = await alice.SetStatusAsync(new SetStatusRequest(Availability.Online, "👩‍👩‍👧‍👦", null, null));

        Assert.Equal("👩‍👩‍👧‍👦", me.CustomStatus?.Emoji);
    }

    [Fact]
    public async Task Expired_statuses_are_hidden_and_cleared()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        await alice.SetStatusAsync(new SetStatusRequest(Availability.Away, "🍕", "Lunch", DateTimeOffset.UtcNow.AddHours(1)));
        await factory.WithDbAsync(db => db.Users
            .Where(u => u.Id == alice.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.StatusExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1))));
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var me = await alice.Client.GetFromJsonAsync<CurrentUserDto>("/users/me", TestJson.Options);
        Assert.Equal((Availability.Away, null), (me!.Availability, me.CustomStatus));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<UserService>().ClearExpiredStatusesAsync(CancellationToken.None);
        }

        var updated = await bobSocket.ExpectAsync<UserDto>(GatewayEvents.UserUpdated);
        Assert.Equal((alice.Id, Availability.Away, null), (updated.Id, updated.Availability, updated.CustomStatus));
        var stored = await factory.WithDbAsync(db => db.Users.AsNoTracking().FirstAsync(u => u.Id == alice.Id));
        Assert.Equal((null, null, null), (stored.StatusEmoji, stored.StatusText, stored.StatusExpiresAt));
    }

    [Fact]
    public async Task Changing_the_password_ends_the_other_sessions()
    {
        using var alice = await factory.CreateUserAsync();
        using var client = factory.CreateClient();

        var response = await TestApi.ReadAsync<AuthResponse>(alice.Client.PostAsJsonAsync(
            "/auth/password", new ChangePasswordRequest("correct horse battery", "a new password")));

        Assert.Equal(alice.Id, response.User.Id);
        var oldRefresh = await client.PostAsJsonAsync("/auth/refresh", new RefreshRequest(alice.Auth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
        var newRefresh = await client.PostAsJsonAsync("/auth/refresh", new RefreshRequest(response.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, newRefresh.StatusCode);
        var login = await client.PostAsJsonAsync("/auth/login", new LoginRequest(alice.Auth.User.Username, "a new password"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Theory]
    [InlineData("currentPassword", "wrong password", "a new password")]
    [InlineData("newPassword", "correct horse battery", "short")]
    public async Task Passwords_are_checked(string field, string current, string next)
    {
        using var alice = await factory.CreateUserAsync();

        var response = await alice.Client.PostAsJsonAsync("/auth/password", new ChangePasswordRequest(current, next));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var client = factory.CreateClient();
        var refresh = await client.PostAsJsonAsync("/auth/refresh", new RefreshRequest(alice.Auth.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }
}
