using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;

namespace Hollow.Server.Tests;

public sealed class MessageTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Authors_can_edit_their_messages()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "helo");
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var unchanged = await TestApi.ReadAsync<MessageDto>(alice.EditAsync(message.Id, "helo"));
        Assert.Null(unchanged.EditedAt);

        var edited = await TestApi.ReadAsync<MessageDto>(alice.EditAsync(message.Id, "  hello  "));

        Assert.Equal("hello", edited.Content);
        Assert.NotNull(edited.EditedAt);
        var pushed = await bobSocket.ExpectAsync<MessageDto>(GatewayEvents.MessageUpdated);
        Assert.Equal((message.Id, "hello"), (pushed.Id, pushed.Content));
        var stored = Assert.Single((await bob.PageAsync(conversation.Id)).Messages);
        Assert.Equal("hello", stored.Content);
        Assert.NotNull(stored.EditedAt);
    }

    [Fact]
    public async Task Deleting_removes_the_message_and_updates_the_conversation()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var first = await alice.SendAsync(conversation.Id, "keep");
        var second = await alice.SendAsync(conversation.Id, "remove");
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync(second.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.DeleteAsync(second.Id)).StatusCode);

        var deleted = await bobSocket.ExpectAsync<MessageDeletedData>(GatewayEvents.MessageDeleted);
        Assert.Equal((conversation.Id, second.Id), (deleted.ConversationId, deleted.Id));
        var updated = await bobSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated);
        Assert.Equal(first.Id, updated.LastMessage!.Id);
        Assert.Equal(updated.LastMessage.CreatedAt, updated.LastActivityAt);
        Assert.Equal(1, updated.UnreadCount);
        Assert.Equal(first.Id, Assert.Single((await bob.PageAsync(conversation.Id)).Messages).Id);
    }

    [Fact]
    public async Task Others_cannot_edit_or_delete()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "mine");

        Assert.Equal(HttpStatusCode.Forbidden, (await bob.EditAsync(message.Id, "x")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bob.DeleteAsync(message.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eve.EditAsync(message.Id, "x")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eve.DeleteAsync(message.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.EditAsync(message.Id, " ")).StatusCode);
        Assert.Equal("mine", Assert.Single((await bob.PageAsync(conversation.Id)).Messages).Content);
    }
}
