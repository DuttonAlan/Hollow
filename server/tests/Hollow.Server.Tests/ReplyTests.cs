using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;

namespace Hollow.Server.Tests;

public sealed class ReplyTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Replies_quote_the_start_of_the_message_they_answer()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var question = await alice.SendAsync(conversation.Id, new string('?', ReplyDto.MaxContentLength + 50));
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        var reply = await bob.ReplyAsync(conversation.Id, question.Id, "yes");

        var expected = new ReplyDto(question.Id, alice.Id, new string('?', ReplyDto.MaxContentLength), 0);
        Assert.Equal(expected, reply.ReplyTo);
        Assert.Equal(expected, (await aliceSocket.ExpectAsync<MessageDto>(GatewayEvents.MessageCreated)).ReplyTo);
        Assert.Equal(expected, (await alice.PageAsync(conversation.Id)).Messages[^1].ReplyTo);
        Assert.Equal(expected, (await alice.ListAsync()).Single(c => c.Id == conversation.Id).LastMessage!.ReplyTo);
        Assert.Null((await alice.SendAsync(conversation.Id, "short")).ReplyTo);
    }

    [Fact]
    public async Task Pages_include_the_authors_of_quoted_messages()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var first = await bob.SendAsync(conversation.Id, "first");
        await alice.ReplyAsync(conversation.Id, first.Id, "answer");

        var page = await alice.PageAsync(conversation.Id, "?limit=1");

        Assert.Equal(alice.Id, Assert.Single(page.Messages).AuthorId);
        Assert.Equal([alice.Id, bob.Id], page.Authors.Select(a => a.Id).Order());
    }

    [Fact]
    public async Task Only_messages_of_the_same_conversation_can_be_answered()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var withBob = await alice.OpenDirectAsync(bob);
        var withCarol = await alice.OpenDirectAsync(carol);
        var elsewhere = await alice.SendAsync(withCarol.Id, "for carol");

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TryReplyAsync(withBob.Id, elsewhere.Id, "hm")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TryReplyAsync(withBob.Id, Guid.NewGuid(), "hm")).StatusCode);
        Assert.Empty((await alice.PageAsync(withBob.Id)).Messages);
    }

    [Fact]
    public async Task Replies_stay_when_the_answered_message_is_deleted()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var question = await alice.SendAsync(conversation.Id, "oops");
        var reply = await bob.ReplyAsync(conversation.Id, question.Id, "what?");

        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync(question.Id)).StatusCode);

        var stored = Assert.Single((await bob.PageAsync(conversation.Id)).Messages);
        Assert.Equal((reply.Id, null), (stored.Id, stored.ReplyTo));
    }
}
