using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Gateway;

namespace Hollow.Server.Tests;

public sealed class PeopleTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Ready_lists_everyone_and_the_users_pins()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        await PinAsync(alice, bob);

        using var socket = await factory.ConnectAsync(alice);
        await socket.ExpectAsync(GatewayEvents.Hello);
        var ready = await socket.ExpectAsync<ReadyData>(GatewayEvents.Ready);

        var ids = ready.Users.Select(u => u.Id).ToList();
        Assert.Contains(alice.Id, ids);
        Assert.Contains(bob.Id, ids);
        Assert.Contains(carol.Id, ids);
        Assert.Equal(bob.Auth.User.Username, ready.Users.Single(u => u.Id == bob.Id).Username);
        Assert.Equal([bob.Id], ready.PinnedUserIds);
    }

    [Fact]
    public async Task Everyone_hears_about_new_accounts()
    {
        using var alice = await factory.CreateUserAsync();
        using var socket = await factory.ConnectReadyAsync(alice);

        using var dave = await factory.CreateUserAsync();

        var created = await socket.ExpectAsync<UserDto>(GatewayEvents.UserCreated);
        Assert.Equal(
            new UserDto(dave.Id, dave.Auth.User.Username, dave.Auth.User.DisplayName, null, dave.Auth.User.AvatarColor, Availability.Online, null), created);
    }

    [Fact]
    public async Task Pins_reach_the_users_other_devices_only_when_they_change()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var socket = await factory.ConnectReadyAsync(alice);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        Assert.Equal(HttpStatusCode.NoContent, (await PinAsync(alice, bob)).StatusCode);
        Assert.Equal(new PinData(bob.Id, true), await socket.ExpectAsync<PinData>(GatewayEvents.PinUpdated));

        Assert.Equal(HttpStatusCode.NoContent, (await PinAsync(alice, bob)).StatusCode);
        await socket.ExpectNothingAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await UnpinAsync(alice, bob)).StatusCode);
        Assert.Equal(new PinData(bob.Id, false), await socket.ExpectAsync<PinData>(GatewayEvents.PinUpdated));

        Assert.Equal(HttpStatusCode.NoContent, (await UnpinAsync(alice, bob)).StatusCode);
        await socket.ExpectNothingAsync();
        await bobSocket.ExpectNothingAsync();
    }

    [Fact]
    public async Task Nobody_can_pin_themselves_or_unknown_users()
    {
        using var alice = await factory.CreateUserAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await PinAsync(alice, alice)).StatusCode);
        var unknown = await alice.Client.PutAsync(new Uri($"/users/{Guid.NewGuid()}/pin", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    private static Task<HttpResponseMessage> PinAsync(TestUser user, TestUser other) =>
        user.Client.PutAsync(new Uri($"/users/{other.Id}/pin", UriKind.Relative), null);

    private static Task<HttpResponseMessage> UnpinAsync(TestUser user, TestUser other) =>
        user.Client.DeleteAsync(new Uri($"/users/{other.Id}/pin", UriKind.Relative));
}
