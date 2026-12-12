using System.Net;
using Hollow.Server.Contracts;

namespace Hollow.Server.Tests;

public sealed class SearchTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Every_word_must_appear_in_the_text_in_any_case()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        await alice.SendAsync(conversation.Id, "The Invoice for the cabin");
        await bob.SendAsync(conversation.Id, "invoices are boring");
        await alice.SendAsync(conversation.Id, "cabin weekend?");

        Assert.Equal(["invoices are boring", "The Invoice for the cabin"], await alice.SearchAsync("voice"));
        Assert.Equal(["The Invoice for the cabin"], await bob.SearchAsync("CABIN  invoice"));
        Assert.Empty(await bob.SearchAsync("invoice lake"));
    }

    [Fact]
    public async Task Files_are_found_by_name()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var file = await alice.UploadAsync("Lease-2026.pdf", "%PDF-1.4"u8.ToArray());
        await alice.SendFilesAsync(conversation.Id, "", file.Id);
        await alice.SendAsync(conversation.Id, "the lease is signed");

        var results = await TestApi.ReadAsync<SearchResults>(bob.TrySearchAsync("lease 2026"));
        Assert.Equal(file.Id, Assert.Single(Assert.Single(results.Messages).Attachments).Id);
        Assert.Equal(alice.Id, Assert.Single(results.Users).Id);
    }

    [Fact]
    public async Task Wildcards_match_only_themselves()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        await alice.SendAsync(conversation.Id, "100% sure");
        await alice.SendAsync(conversation.Id, "file_name.txt");
        await alice.SendAsync(conversation.Id, "1000 sure");

        Assert.Equal(["100% sure"], await alice.SearchAsync("0%"));
        Assert.Equal(["file_name.txt"], await alice.SearchAsync("e_n"));
        Assert.Empty(await alice.SearchAsync("\\"));
    }

    [Fact]
    public async Task Only_the_callers_conversations_are_searched_or_one_of_them()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var withBob = await alice.OpenDirectAsync(bob);
        var withCarol = await alice.OpenDirectAsync(carol);
        var secret = $"pineapple-{Guid.NewGuid():N}";
        await alice.SendAsync(withBob.Id, $"{secret} for bob");
        await carol.SendAsync(withCarol.Id, $"{secret} for alice");

        Assert.Equal([$"{secret} for alice", $"{secret} for bob"], await alice.SearchAsync(secret));
        Assert.Equal([$"{secret} for bob"], await alice.SearchAsync(secret, $"&conversationId={withBob.Id}"));
        Assert.Equal([$"{secret} for bob"], await bob.SearchAsync(secret));
        Assert.Empty(await eve.SearchAsync(secret));
        Assert.Equal(HttpStatusCode.NotFound, (await eve.TrySearchAsync(secret, $"&conversationId={withBob.Id}")).StatusCode);
    }

    [Fact]
    public async Task Results_page_backwards()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        for (var i = 1; i <= 3; i++)
        {
            await alice.SendAsync(conversation.Id, $"photo {i}");
        }

        var first = await TestApi.ReadAsync<SearchResults>(alice.TrySearchAsync("photo", "&limit=2"));
        Assert.Equal(["photo 3", "photo 2"], first.Messages.Select(m => m.Content));
        Assert.True(first.HasMore);

        var next = await TestApi.ReadAsync<SearchResults>(alice.TrySearchAsync("photo", $"&limit=2&before={first.Messages[^1].Id}"));
        Assert.Equal(["photo 1"], next.Messages.Select(m => m.Content));
        Assert.False(next.HasMore);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_search_needs_words(string query)
    {
        using var alice = await factory.CreateUserAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySearchAsync(query)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySearchAsync(new string('a', 201))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySearchAsync(string.Join(' ', Enumerable.Range(0, 11)))).StatusCode);
    }
}
