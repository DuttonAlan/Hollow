using Hollow.Server.Infrastructure.Gateway;

namespace Hollow.Server.Tests;

public sealed class PresenceTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Others_hear_when_a_user_comes_online_and_goes_offline()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        using var bobSocket = await factory.ConnectReadyAsync(bob);
        Assert.True(await aliceSocket.ReceivePresenceAsync(bob));

        await bobSocket.CloseAsync();
        Assert.False(await aliceSocket.ReceivePresenceAsync(bob));
    }

    [Fact]
    public async Task Ready_lists_who_is_online_including_the_user()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        using var bobSocket = await factory.ConnectAsync(bob);
        await bobSocket.ExpectAsync(GatewayEvents.Hello);
        var ready = await bobSocket.ExpectAsync<ReadyData>(GatewayEvents.Ready);

        Assert.Contains(alice.Id, ready.OnlineUserIds);
        Assert.Contains(bob.Id, ready.OnlineUserIds);
        Assert.DoesNotContain(carol.Id, ready.OnlineUserIds);
    }

    [Fact]
    public async Task A_user_stays_online_while_one_of_their_devices_is_connected()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var laptop = await factory.ConnectReadyAsync(bob);
        Assert.True(await aliceSocket.ReceivePresenceAsync(bob));
        using var desktop = await factory.ConnectReadyAsync(bob);

        await laptop.CloseAsync();
        await WaitForOfflineDelayAsync();
        await aliceSocket.ExpectNoPresenceAsync(bob);

        await desktop.CloseAsync();
        Assert.False(await aliceSocket.ReceivePresenceAsync(bob));
    }

    [Fact]
    public async Task Reconnecting_quickly_is_not_announced()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var first = await factory.ConnectReadyAsync(bob);
        Assert.True(await aliceSocket.ReceivePresenceAsync(bob));

        await first.CloseAsync();
        using var second = await factory.ConnectReadyAsync(bob);
        await WaitForOfflineDelayAsync();
        await aliceSocket.ExpectNoPresenceAsync(bob);

        await second.CloseAsync();
        Assert.False(await aliceSocket.ReceivePresenceAsync(bob));
    }

    private static Task WaitForOfflineDelayAsync() =>
        Task.Delay(TimeSpan.FromSeconds(HollowFactory.OfflineDelaySeconds + 0.5));
}
