using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;

namespace Hollow.Server.Tests;

public sealed class HideTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Hiding_applies_to_the_member_only_and_reaches_their_devices()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        Assert.False(conversation.IsHidden);
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.SetHiddenAsync(conversation.Id, true)).StatusCode);

        Assert.True((await aliceSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated)).IsHidden);
        await bobSocket.ExpectNothingAsync();
        Assert.True(Assert.Single(await alice.ListAsync()).IsHidden);
        Assert.False(Assert.Single(await bob.ListAsync()).IsHidden);

        // Hiding again changes nothing and sends nothing.
        Assert.Equal(HttpStatusCode.NoContent, (await alice.SetHiddenAsync(conversation.Id, true)).StatusCode);
        await aliceSocket.ExpectNothingAsync();

        await alice.SetHiddenAsync(conversation.Id, false);
        Assert.False((await aliceSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated)).IsHidden);
    }

    [Fact]
    public async Task A_new_message_shows_the_conversation_again()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        await alice.SetHiddenAsync(conversation.Id, true);
        await bob.SetHiddenAsync(conversation.Id, true);

        await bob.SendAsync(conversation.Id, "still there?");

        Assert.False(Assert.Single(await alice.ListAsync()).IsHidden);
        Assert.False(Assert.Single(await bob.ListAsync()).IsHidden);
    }

    [Fact]
    public async Task Only_members_can_hide()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);

        Assert.Equal(HttpStatusCode.NotFound, (await eve.SetHiddenAsync(conversation.Id, true)).StatusCode);
    }
}
