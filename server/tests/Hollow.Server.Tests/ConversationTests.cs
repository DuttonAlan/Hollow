using System.Net;
using System.Net.Http.Json;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Tests;

public sealed class ConversationTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Opening_a_direct_conversation_twice_returns_the_same_one()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();

        var created = await alice.Client.PostAsJsonAsync("/conversations/direct", new CreateDirectRequest(bob.Id));
        var again = await bob.Client.PostAsJsonAsync("/conversations/direct", new CreateDirectRequest(alice.Id));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var a = (await created.Content.ReadFromJsonAsync<ConversationDto>(TestJson.Options))!;
        var b = (await again.Content.ReadFromJsonAsync<ConversationDto>(TestJson.Options))!;
        Assert.Equal(a.Id, b.Id);
        Assert.Equal(ConversationKind.Direct, a.Kind);
        Assert.Equal([alice.Id, bob.Id], a.Members.Select(m => m.Id).Order());
    }

    [Fact]
    public async Task Direct_conversation_needs_another_existing_user()
    {
        using var alice = await factory.CreateUserAsync();

        var self = await alice.Client.PostAsJsonAsync("/conversations/direct", new CreateDirectRequest(alice.Id));
        var ghost = await alice.Client.PostAsJsonAsync("/conversations/direct", new CreateDirectRequest(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ghost.StatusCode);
    }

    [Fact]
    public async Task Conversations_are_sorted_by_last_activity_and_show_the_last_message()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var withBob = await alice.OpenDirectAsync(bob);
        var withCarol = await alice.OpenDirectAsync(carol);

        Assert.Equal([withCarol.Id, withBob.Id], (await alice.ListAsync()).Select(c => c.Id));

        await bob.SendAsync(withBob.Id, "hi alice");

        var list = await alice.ListAsync();
        Assert.Equal([withBob.Id, withCarol.Id], list.Select(c => c.Id));
        Assert.Equal("hi alice", list[0].LastMessage!.Content);
        Assert.Null(list[1].LastMessage);
        Assert.DoesNotContain(await carol.ListAsync(), c => c.Id == withBob.Id);
    }

    [Fact]
    public async Task Messages_page_backwards_with_a_cursor()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        for (var i = 1; i <= 5; i++)
        {
            await (i % 2 == 0 ? bob : alice).SendAsync(conversation.Id, $"message {i}");
        }

        var newest = await alice.PageAsync(conversation.Id, "?limit=2");
        Assert.Equal(["message 4", "message 5"], newest.Messages.Select(m => m.Content));
        Assert.True(newest.HasMore);

        var older = await alice.PageAsync(conversation.Id, $"?limit=2&before={newest.Messages[0].Id}");
        Assert.Equal(["message 2", "message 3"], older.Messages.Select(m => m.Content));

        var oldest = await bob.PageAsync(conversation.Id, $"?limit=2&before={older.Messages[0].Id}");
        Assert.Equal(["message 1"], oldest.Messages.Select(m => m.Content));
        Assert.False(oldest.HasMore);
        Assert.True(oldest.HasNewer);
        Assert.False(newest.HasNewer);
    }

    [Fact]
    public async Task Messages_page_forwards_and_around_a_message()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var sent = new List<MessageDto>();
        for (var i = 1; i <= 7; i++)
        {
            sent.Add(await alice.SendAsync(conversation.Id, $"message {i}"));
        }

        var around = await bob.PageAsync(conversation.Id, $"?limit=4&around={sent[3].Id}");
        Assert.Equal(["message 2", "message 3", "message 4", "message 5"], around.Messages.Select(m => m.Content));
        Assert.True(around.HasMore);
        Assert.True(around.HasNewer);

        var newer = await bob.PageAsync(conversation.Id, $"?limit=1&after={around.Messages[^1].Id}");
        Assert.Equal(["message 6"], newer.Messages.Select(m => m.Content));
        Assert.True(newer.HasMore);
        Assert.True(newer.HasNewer);

        var newest = await bob.PageAsync(conversation.Id, $"?limit=5&after={newer.Messages[0].Id}");
        Assert.Equal(["message 7"], newest.Messages.Select(m => m.Content));
        Assert.False(newest.HasNewer);

        var nothingNewer = await bob.PageAsync(conversation.Id, $"?after={sent[^1].Id}");
        Assert.Empty(nothingNewer.Messages);
        Assert.True(nothingNewer.HasMore);
        Assert.False(nothingNewer.HasNewer);

        // A deleted message still works as a place in time.
        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync(sent[0].Id)).StatusCode);
        var start = await bob.PageAsync(conversation.Id, $"?limit=2&around={sent[0].Id}");
        Assert.Equal(["message 2"], start.Messages.Select(m => m.Content));
        Assert.False(start.HasMore);
        Assert.True(start.HasNewer);

        var both = await bob.Client.GetAsync(
            new Uri($"/conversations/{conversation.Id}/messages?before={sent[2].Id}&after={sent[1].Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.BadRequest, both.StatusCode);
    }

    [Fact]
    public async Task Only_members_can_read_and_write()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);

        var read = await eve.Client.GetAsync(new Uri($"/conversations/{conversation.Id}/messages", UriKind.Relative));
        var write = await eve.Client.PostAsJsonAsync($"/conversations/{conversation.Id}/messages", new SendMessageRequest("hi", null));

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, write.StatusCode);
    }

    [Fact]
    public async Task Sending_validates_content_and_echoes_the_nonce()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var url = $"/conversations/{conversation.Id}/messages";

        var blank = await alice.Client.PostAsJsonAsync(url, new SendMessageRequest("   ", null));
        var tooLong = await alice.Client.PostAsJsonAsync(url, new SendMessageRequest(new string('x', 4001), null));
        var ok = await alice.Client.PostAsJsonAsync(url, new SendMessageRequest("  hello  ", "nonce-1"));

        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var message = (await ok.Content.ReadFromJsonAsync<MessageDto>(TestJson.Options))!;
        Assert.Equal("hello", message.Content);
        Assert.Equal("nonce-1", message.Nonce);
        Assert.Equal(alice.Id, message.AuthorId);
    }

    [Fact]
    public async Task Users_can_be_found_by_username_prefix_first()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        using var searcher = await factory.CreateUserAsync($"zed{suffix}");
        using var exact = await factory.CreateUserAsync($"kim{suffix}");
        using var inner = await factory.CreateUserAsync($"a_kim{suffix}");

        var found = await searcher.Client.GetFromJsonAsync<List<UserDto>>($"/users?search=KIM{suffix}", TestJson.Options);
        var self = await searcher.Client.GetFromJsonAsync<List<UserDto>>($"/users?search=zed{suffix}", TestJson.Options);

        Assert.Equal([exact.Id, inner.Id], found!.Select(u => u.Id));
        Assert.Empty(self!);
    }
}
