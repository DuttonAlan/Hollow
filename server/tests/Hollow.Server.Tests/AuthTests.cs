using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Hollow.Server.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Tests;

public sealed class AuthTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    private const string Password = "correct horse battery";

    [Fact]
    public async Task Bootstrap_invite_registers_an_admin_and_works_once()
    {
        // The fixture's database starts empty, so the server created a bootstrap invite at startup.
        using var client = factory.CreateClient();
        var code = await factory.WithDbAsync(db => db.Invites.Where(i => i.GrantsAdmin).Select(i => i.Code).SingleAsync());

        var first = await RegisterAsync(client, "Admin", code);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var auth = await ReadAuthAsync(first);
        Assert.True(auth.User.IsAdmin);
        Assert.Equal("admin", auth.User.Username);

        var second = await RegisterAsync(client, "someone", code);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Contains("inviteCode", await second.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Regular_invites_register_non_admins_and_accept_sloppy_codes()
    {
        using var client = factory.CreateClient();
        var code = await factory.CreateInviteAsync();

        var response = await RegisterAsync(client, "sloppy", $"  {code.Replace("-", "", StringComparison.Ordinal).ToLowerInvariant()} ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await ReadAuthAsync(response)).User.IsAdmin);
    }

    [Fact]
    public async Task Expired_and_unknown_invites_are_rejected()
    {
        using var client = factory.CreateClient();
        var expired = await factory.CreateInviteAsync(DateTimeOffset.UtcNow.AddMinutes(-1));

        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(client, "late", expired)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(client, "nobody", "AAAA-BBBB-CCCC")).StatusCode);
    }

    [Fact]
    public async Task Usernames_are_unique_ignoring_case_and_the_invite_stays_unused()
    {
        using var client = factory.CreateClient();
        await factory.CreateUserAsync("taken");
        var code = await factory.CreateInviteAsync();

        var response = await RegisterAsync(client, "TAKEN", code);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("username", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(client, "nottaken", code)).StatusCode);
    }

    [Theory]
    [InlineData("ab", "Name", Password, "username")]
    [InlineData("has space", "Name", Password, "username")]
    [InlineData("valid", "", Password, "displayName")]
    [InlineData("valid", "Name", "short", "password")]
    public async Task Invalid_registrations_are_rejected_per_field(string username, string displayName, string password, string field)
    {
        using var client = factory.CreateClient();
        var code = await factory.CreateInviteAsync();

        var response = await client.PostAsJsonAsync("/auth/register", new RegisterRequest(username, displayName, password, code));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_checks_the_password()
    {
        using var client = factory.CreateClient();
        await factory.CreateUserAsync("loginuser");

        var ok = await client.PostAsJsonAsync("/auth/login", new LoginRequest("LoginUser", Password));
        var wrong = await client.PostAsJsonAsync("/auth/login", new LoginRequest("loginuser", "wrong password"));
        var unknown = await client.PostAsJsonAsync("/auth/login", new LoginRequest("ghost", Password));

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    [Fact]
    public async Task Access_token_authenticates_requests()
    {
        using var user = await factory.CreateUserAsync();
        using var anonymous = factory.CreateClient();

        var me = await user.Client.GetFromJsonAsync<CurrentUserDto>("/users/me", TestJson.Options);

        Assert.Equal(user.Id, me!.Id);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(new Uri("/users/me", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_and_reuse_revokes_the_whole_session()
    {
        using var user = await factory.CreateUserAsync();
        using var client = factory.CreateClient();
        var first = user.Auth.RefreshToken;
        var second = await RefreshAsync(client, first);
        var third = await RefreshAsync(client, second);
        Assert.Equal(3, new[] { first, second, third }.Distinct().Count());

        // The second token was used, so it did arrive. The first one again looks like theft and takes the third down.
        await AssertRefusedAsync(client, first);
        await AssertRefusedAsync(client, third);
    }

    [Fact]
    public async Task Refresh_can_be_retried_if_the_answer_was_lost()
    {
        using var user = await factory.CreateUserAsync();
        using var client = factory.CreateClient();
        var first = user.Auth.RefreshToken;

        await RefreshAsync(client, first);
        await RefreshAsync(client, first);
        var received = await RefreshAsync(client, first);

        await RefreshAsync(client, received);
    }

    [Fact]
    public async Task Retrying_a_refresh_replaces_the_token_issued_before()
    {
        using var user = await factory.CreateUserAsync();
        using var client = factory.CreateClient();
        var first = user.Auth.RefreshToken;
        var replaced = await RefreshAsync(client, first);
        var current = await RefreshAsync(client, first);

        // Both exist, so two clients hold a copy of the first token.
        await AssertRefusedAsync(client, replaced);
        await AssertRefusedAsync(client, current);
    }

    [Fact]
    public async Task Refresh_can_not_be_retried_later()
    {
        using var user = await factory.CreateUserAsync();
        using var client = factory.CreateClient();
        var first = user.Auth.RefreshToken;
        var second = await RefreshAsync(client, first);
        await factory.WithDbAsync(db => db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.RevokedAt != null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow.AddMinutes(-6))));

        await AssertRefusedAsync(client, first);
        await AssertRefusedAsync(client, second);
    }

    [Fact]
    public async Task Simultaneous_refreshes_leave_one_working_token()
    {
        using var user = await factory.CreateUserAsync();
        using var client = factory.CreateClient();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshAsync(client, user.Auth.RefreshToken)));

        Assert.Equal(1, await factory.WithDbAsync(db =>
            db.RefreshTokens.CountAsync(t => t.UserId == user.Id && t.RevokedAt == null)));
    }

    [Fact]
    public async Task Logout_also_ends_a_session_that_was_just_refreshed()
    {
        using var user = await factory.CreateUserAsync();
        using var client = factory.CreateClient();
        var first = user.Auth.RefreshToken;
        var second = await RefreshAsync(client, first);

        await client.PostAsJsonAsync("/auth/logout", new RefreshRequest(second));

        await AssertRefusedAsync(client, first);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        using var user = await factory.CreateUserAsync();
        using var client = factory.CreateClient();

        var logout = await client.PostAsJsonAsync("/auth/logout", new RefreshRequest(user.Auth.RefreshToken));
        var refresh = await client.PostAsJsonAsync("/auth/refresh", new RefreshRequest(user.Auth.RefreshToken));

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Only_admins_manage_invites()
    {
        using var user = await factory.CreateUserAsync();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await user.Client.PostAsJsonAsync("/invites", new CreateInviteRequest(24))).StatusCode);

        await factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsAdmin, true)));

        var created = await user.Client.PostAsJsonAsync("/invites", new CreateInviteRequest(24));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var invite = (await created.Content.ReadFromJsonAsync<InviteDto>(TestJson.Options))!;
        Assert.InRange(invite.ExpiresAt!.Value, DateTimeOffset.UtcNow.AddHours(23), DateTimeOffset.UtcNow.AddHours(25));

        var listed = await user.Client.GetFromJsonAsync<List<InviteDto>>("/invites", TestJson.Options);
        Assert.Contains(listed!, i => i.Id == invite.Id);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await user.Client.PostAsJsonAsync("/invites", new CreateInviteRequest(10_000))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await user.Client.DeleteAsync(new Uri($"/invites/{invite.Id}", UriKind.Relative))).StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(anonymous, "deleted", invite.Code)).StatusCode);
    }

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string username, string code) =>
        client.PostAsJsonAsync("/auth/register", new RegisterRequest(username, "Display", Password, code));

    private static async Task<string> RefreshAsync(HttpClient client, string refreshToken)
    {
        var response = await client.PostAsJsonAsync("/auth/refresh", new RefreshRequest(refreshToken));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ReadAuthAsync(response)).RefreshToken;
    }

    private static async Task AssertRefusedAsync(HttpClient client, string refreshToken) =>
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/auth/refresh", new RefreshRequest(refreshToken))).StatusCode);

    private static async Task<AuthResponse> ReadAuthAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options))!;
}
