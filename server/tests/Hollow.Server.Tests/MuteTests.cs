using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;

namespace Hollow.Server.Tests;

public sealed class MuteTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Muting_applies_to_the_member_only_and_reaches_their_devices()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        Assert.False(conversation.IsMuted);
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.SetMutedAsync(conversation.Id, true)).StatusCode);

        Assert.True((await aliceSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated)).IsMuted);
        await bobSocket.ExpectNothingAsync();
        Assert.True(Assert.Single(await alice.ListAsync()).IsMuted);
        Assert.False(Assert.Single(await bob.ListAsync()).IsMuted);

        // Muting again changes nothing and sends nothing.
        Assert.Equal(HttpStatusCode.NoContent, (await alice.SetMutedAsync(conversation.Id, true)).StatusCode);
        await aliceSocket.ExpectNothingAsync();

        await alice.SetMutedAsync(conversation.Id, false);
        Assert.False((await aliceSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated)).IsMuted);
    }

    [Fact]
    public async Task Muted_conversations_still_push_messages_and_count_them_as_unread()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        await bob.SetMutedAsync(conversation.Id, true);
        using var socket = await factory.ConnectReadyAsync(bob);

        await alice.SendAsync(conversation.Id, "hi");

        await socket.ExpectAsync(GatewayEvents.MessageCreated);
        Assert.Equal(1, Assert.Single(await bob.ListAsync()).UnreadCount);
    }

    [Fact]
    public async Task Only_members_can_mute()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);

        Assert.Equal(HttpStatusCode.NotFound, (await eve.SetMutedAsync(conversation.Id, true)).StatusCode);
    }
}
