using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;

namespace Hollow.Server.Tests;

public sealed class ReadStateTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Messages_from_others_are_unread_until_marked_as_read()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var first = await alice.SendAsync(conversation.Id, "one");
        var second = await alice.SendAsync(conversation.Id, "two");
        using var socket = await factory.ConnectAsync(bob);
        await socket.ExpectAsync(GatewayEvents.Hello);

        var ready = await socket.ExpectAsync<ReadyData>(GatewayEvents.Ready);
        Assert.Equal(2, Assert.Single(ready.Conversations).UnreadCount);
        Assert.Equal(0, await UnreadAsync(alice));

        Assert.Equal(HttpStatusCode.NoContent, (await bob.MarkReadAsync(conversation.Id, first.Id)).StatusCode);
        Assert.Equal(1, (await socket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated)).UnreadCount);

        await bob.MarkReadAsync(conversation.Id, second.Id);
        Assert.Equal(0, (await socket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated)).UnreadCount);

        // Going back changes nothing and sends nothing.
        Assert.Equal(HttpStatusCode.NoContent, (await bob.MarkReadAsync(conversation.Id, first.Id)).StatusCode);
        await socket.ExpectNothingAsync();
        Assert.Equal(0, await UnreadAsync(bob));
    }

    [Fact]
    public async Task Marking_an_unknown_later_id_does_not_hide_future_messages()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        await alice.SendAsync(conversation.Id, "one");

        await bob.MarkReadAsync(conversation.Id, Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"));
        Assert.Equal(0, await UnreadAsync(bob));

        await alice.SendAsync(conversation.Id, "two");
        Assert.Equal(1, await UnreadAsync(bob));
    }

    [Fact]
    public async Task Sending_marks_the_conversation_as_read()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        await alice.SendAsync(conversation.Id, "question");

        await bob.SendAsync(conversation.Id, "answer");

        Assert.Equal(0, await UnreadAsync(bob));
        Assert.Equal(1, await UnreadAsync(alice));
    }

    [Fact]
    public async Task Marking_all_as_read_clears_every_conversation()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var withAlice = await alice.OpenDirectAsync(bob);
        var group = await carol.CreateGroupAsync("Group", alice, bob);
        await carol.OpenDirectAsync(bob);
        await alice.SendAsync(withAlice.Id, "one");
        await carol.SendAsync(group.Id, "two");
        await carol.SendAsync(group.Id, "three");
        using var socket = await factory.ConnectReadyAsync(bob);

        var response = await bob.Client.PostAsync(new Uri("/conversations/read", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var updated = new[]
        {
            await socket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated),
            await socket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated),
        };
        Assert.Equal(new[] { withAlice.Id, group.Id }.Order(), updated.Select(c => c.Id).Order());
        Assert.All(updated, c => Assert.Equal(0, c.UnreadCount));
        await socket.ExpectNothingAsync();
        Assert.All(await bob.ListAsync(), c => Assert.Equal(0, c.UnreadCount));
        // Only the caller's read positions move.
        Assert.Equal(2, (await alice.ListAsync()).Single(c => c.Id == group.Id).UnreadCount);
    }

    [Fact]
    public async Task Only_members_can_mark_as_read()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "hi");

        Assert.Equal(HttpStatusCode.NotFound, (await eve.MarkReadAsync(conversation.Id, message.Id)).StatusCode);
    }

    private static async Task<int> UnreadAsync(TestUser user) => Assert.Single(await user.ListAsync()).UnreadCount;
}
