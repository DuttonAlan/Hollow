using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services;

namespace Hollow.Server.Tests;

public sealed class ReactionTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Members_add_and_remove_their_reactions()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "lunch?");
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        Assert.Equal(HttpStatusCode.NoContent, (await bob.ReactAsync(message.Id, "👍")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.ReactAsync(message.Id, "👍")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.ReactAsync(message.Id, "🇩🇪")).StatusCode);

        var added = await aliceSocket.ExpectAsync<ReactionData>(GatewayEvents.ReactionAdded);
        Assert.Equal((conversation.Id, message.Id, bob.Id, "👍"), (added.ConversationId, added.MessageId, added.UserId, added.Emoji));
        Assert.Equal("🇩🇪", (await aliceSocket.ExpectAsync<ReactionData>(GatewayEvents.ReactionAdded)).Emoji);
        await aliceSocket.ExpectNothingAsync();

        var stored = Assert.Single((await alice.PageAsync(conversation.Id)).Messages);
        Assert.Equal([new ReactionDto(bob.Id, "👍"), new ReactionDto(alice.Id, "🇩🇪")], stored.Reactions);
        Assert.Equal(2, (await bob.ListAsync()).Single(c => c.Id == conversation.Id).LastMessage!.Reactions.Count);

        Assert.Equal(HttpStatusCode.NoContent, (await bob.UnreactAsync(message.Id, "👍")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.UnreactAsync(message.Id, "👍")).StatusCode);
        var removed = await aliceSocket.ExpectAsync<ReactionData>(GatewayEvents.ReactionRemoved);
        Assert.Equal((bob.Id, "👍"), (removed.UserId, removed.Emoji));
        await aliceSocket.ExpectNothingAsync();
        Assert.Equal([new ReactionDto(alice.Id, "🇩🇪")], Assert.Single((await bob.PageAsync(conversation.Id)).Messages).Reactions);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("1")]
    [InlineData("é")]
    [InlineData("👍👍")]
    [InlineData("👍 ")]
    public async Task Only_one_emoji_is_accepted(string emoji)
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "hi");

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.ReactAsync(message.Id, emoji)).StatusCode);
    }

    [Theory]
    [InlineData("❤️")]
    [InlineData("1️⃣")]
    [InlineData("👨‍👩‍👧‍👦")]
    [InlineData("👋🏽")]
    public async Task Emoji_sequences_count_as_one(string emoji)
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "hi");

        Assert.Equal(HttpStatusCode.NoContent, (await alice.ReactAsync(message.Id, emoji)).StatusCode);
        Assert.Equal(emoji, Assert.Single(Assert.Single((await alice.PageAsync(conversation.Id)).Messages).Reactions).Emoji);
    }

    [Fact]
    public async Task A_message_has_a_limited_number_of_different_emoji()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "react to me");
        var emoji = Enumerable.Range(0, ReactionService.MaxEmojiPerMessage + 1).Select(i => char.ConvertFromUtf32(0x1F600 + i)).ToList();

        foreach (var e in emoji.SkipLast(1))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await alice.ReactAsync(message.Id, e)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.ReactAsync(message.Id, emoji[^1])).StatusCode);
        // One that is there already is still fine.
        Assert.Equal(HttpStatusCode.NoContent, (await bob.ReactAsync(message.Id, emoji[0])).StatusCode);
    }

    [Fact]
    public async Task Non_members_cannot_react_and_deleting_the_message_removes_reactions()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "private");

        Assert.Equal(HttpStatusCode.NotFound, (await eve.ReactAsync(message.Id, "👀")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eve.UnreactAsync(message.Id, "👀")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.ReactAsync(message.Id, "👀")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync(message.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.ReactAsync(message.Id, "👀")).StatusCode);
    }
}
