using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services;

namespace Hollow.Server.Tests;

public sealed class PinTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Members_pin_and_unpin_messages()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var address = await alice.SendAsync(conversation.Id, "The cabin is at 12 Lake Road");
        var code = await alice.SendAsync(conversation.Id, "Door code 4711");
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        Assert.Equal(HttpStatusCode.NoContent, (await bob.PinAsync(address.Id)).StatusCode);
        var pinned = await aliceSocket.ExpectAsync<MessagePinData>(GatewayEvents.MessagePinned);
        Assert.Equal((conversation.Id, address.Id, bob.Id), (pinned.ConversationId, pinned.MessageId, pinned.Pin!.UserId));

        // Pinning again changes nothing, also not who pinned it.
        Assert.Equal(HttpStatusCode.NoContent, (await alice.PinAsync(address.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.PinAsync(code.Id)).StatusCode);
        Assert.Equal(code.Id, (await aliceSocket.ExpectAsync<MessagePinData>(GatewayEvents.MessagePinned)).MessageId);
        await aliceSocket.ExpectNothingAsync();

        var pins = await alice.PinsAsync(conversation.Id);
        Assert.Equal([code.Id, address.Id], pins.Messages.Select(m => m.Id));
        Assert.Equal(bob.Id, pins.Messages[1].Pin!.UserId);
        Assert.Equal([alice.Id, bob.Id], pins.Users.Select(u => u.Id).Order());
        Assert.Equal(pinned.Pin, Assert.Single((await alice.PageAsync(conversation.Id)).Messages, m => m.Id == address.Id).Pin);
        Assert.Equal(alice.Id, (await bob.ListAsync()).Single(c => c.Id == conversation.Id).LastMessage!.Pin!.UserId);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.UnpinAsync(address.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.UnpinAsync(address.Id)).StatusCode);
        var unpinned = await aliceSocket.ExpectAsync<MessagePinData>(GatewayEvents.MessageUnpinned);
        Assert.Equal((address.Id, null), (unpinned.MessageId, unpinned.Pin));
        await aliceSocket.ExpectNothingAsync();
        Assert.Equal([code.Id], (await bob.PinsAsync(conversation.Id)).Messages.Select(m => m.Id));
    }

    [Fact]
    public async Task Non_members_cannot_see_or_change_pins_and_deleted_messages_leave_them()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "private");

        Assert.Equal(HttpStatusCode.NotFound, (await eve.PinAsync(message.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eve.UnpinAsync(message.Id)).StatusCode);
        var list = await eve.Client.GetAsync(new Uri($"/conversations/{conversation.Id}/pins", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, list.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await bob.PinAsync(message.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync(message.Id)).StatusCode);
        Assert.Empty((await bob.PinsAsync(conversation.Id)).Messages);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PinAsync(message.Id)).StatusCode);
    }

    [Fact]
    public async Task A_conversation_has_a_limited_number_of_pins()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var messages = new List<MessageDto>();
        for (var i = 0; i <= PinService.MaxPinsPerConversation; i++)
        {
            messages.Add(await alice.SendAsync(conversation.Id, $"note {i}"));
        }

        foreach (var message in messages.SkipLast(1))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await alice.PinAsync(message.Id)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await bob.PinAsync(messages[^1].Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.UnpinAsync(messages[0].Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.PinAsync(messages[^1].Id)).StatusCode);
    }
}
