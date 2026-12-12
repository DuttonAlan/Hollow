using System.Net;
using System.Text;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.Storage;
using SkiaSharp;

namespace Hollow.Server.Tests;

public sealed class CustomEmojiTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Everyone_hears_about_a_new_emoji_and_can_see_it()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var emoji = await alice.CreateEmojiAsync(":Party_Ghost:", TestImages.Png(600, 300));

        Assert.Equal(("party_ghost", false, (Guid?)alice.Id), (emoji.Name, emoji.IsAnimated, emoji.CreatedById));
        Assert.Equal(emoji.Id, (await bobSocket.ExpectAsync<CustomEmojiDto>(GatewayEvents.EmojiCreated)).Id);
        var response = await bob.Client.GetAsync(new Uri($"/emoji/{emoji.Id}", UriKind.Relative));
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        using var picture = SKBitmap.Decode(bytes);
        // Made small, keeping its proportions.
        Assert.Equal((EmojiImage.Edge, EmojiImage.Edge / 2), (picture.Width, picture.Height));
        Assert.False(Encoding.ASCII.GetString(bytes).Contains(TestImages.Secret, StringComparison.Ordinal));

        using var aliceSocket = await factory.ConnectAsync(alice);
        await aliceSocket.ExpectAsync(GatewayEvents.Hello);
        var ready = await aliceSocket.ExpectAsync<ReadyData>(GatewayEvents.Ready);
        Assert.Contains(ready.Emoji, e => e.Id == emoji.Id);
    }

    [Fact]
    public async Task Animated_gifs_keep_their_frames_but_not_their_metadata()
    {
        using var alice = await factory.CreateUserAsync();

        var emoji = await alice.CreateEmojiAsync("dance", TestImages.Gif());

        Assert.True(emoji.IsAnimated);
        var response = await alice.Client.GetAsync(new Uri($"/emoji/{emoji.Id}", UriKind.Relative));
        Assert.Equal("image/gif", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        using var codec = SKCodec.Create(new MemoryStream(bytes));
        Assert.Equal(2, codec.FrameCount);
        Assert.False(Encoding.ASCII.GetString(bytes).Contains(TestImages.Secret, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("with space")]
    [InlineData("ünicode")]
    [InlineData("this_name_is_much_too_long_for_an_emoji")]
    public async Task Names_must_be_short_words(string name)
    {
        using var alice = await factory.CreateUserAsync();

        var response = await alice.TryCreateEmojiAsync(name, TestImages.Png(10, 10));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Names_are_unique()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        await alice.CreateEmojiAsync("taken", TestImages.Png(10, 10));

        var response = await bob.TryCreateEmojiAsync("TAKEN", TestImages.Png(10, 10));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Only_images_are_accepted()
    {
        using var alice = await factory.CreateUserAsync();

        var response = await alice.TryCreateEmojiAsync("text", "not an image"u8.ToArray(), "emoji.txt");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Custom_emoji_can_be_reactions_once_they_exist()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var message = await alice.SendAsync(conversation.Id, "hi");

        Assert.Equal(HttpStatusCode.BadRequest, (await bob.ReactAsync(message.Id, ":wave_ghost:")).StatusCode);
        await alice.CreateEmojiAsync("wave_ghost", TestImages.Png(10, 10));
        Assert.Equal(HttpStatusCode.NoContent, (await bob.ReactAsync(message.Id, ":wave_ghost:")).StatusCode);

        var page = await alice.PageAsync(conversation.Id);
        Assert.Equal(":wave_ghost:", Assert.Single(Assert.Single(page.Messages).Reactions).Emoji);
    }

    [Fact]
    public async Task Anyone_can_delete_an_emoji_and_everyone_hears_about_it()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var emoji = await alice.CreateEmojiAsync("gone", TestImages.Png(10, 10));
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        var response = await bob.Client.DeleteAsync(new Uri($"/emoji/{emoji.Id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(emoji.Id, (await aliceSocket.ExpectAsync<DeletedData>(GatewayEvents.EmojiDeleted)).Id);
        var picture = await alice.Client.GetAsync(new Uri($"/emoji/{emoji.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, picture.StatusCode);
        var again = await bob.Client.DeleteAsync(new Uri($"/emoji/{emoji.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        // The name is free again.
        await bob.CreateEmojiAsync("gone", TestImages.Png(10, 10));
    }
}
