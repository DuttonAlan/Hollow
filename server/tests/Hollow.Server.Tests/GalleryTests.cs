using System.Net;
using System.Text;
using Hollow.Server.Contracts;

namespace Hollow.Server.Tests;

public sealed class GalleryTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Members_see_the_images_of_a_conversation_newest_first()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Trip", bob);

        var lake = await alice.UploadAsync("lake.png", TestImages.Png(40, 30));
        var notes = await alice.UploadAsync("notes.txt", Encoding.UTF8.GetBytes("bring a tent"));
        var cabin = await alice.UploadAsync("cabin.jpg", TestImages.Jpeg(30, 40));
        var first = await alice.SendFilesAsync(group.Id, "Day one", lake.Id, notes.Id, cabin.Id);
        await bob.SendAsync(group.Id, "Nice!");
        var boat = await bob.UploadAsync("boat.png", TestImages.Png(20, 20));
        var second = await bob.SendFilesAsync(group.Id, "", boat.Id);
        var unsent = await alice.UploadAsync("draft.png", TestImages.Png(20, 20));

        var gallery = await bob.GalleryAsync(group.Id);
        Assert.Equal([boat.Id, lake.Id, cabin.Id], gallery.Images.Select(i => i.Image.Id));
        var stored = (await bob.PageAsync(group.Id)).Messages.Single(m => m.Id == second.Id);
        Assert.Equal((second.Id, bob.Id, stored.CreatedAt), (gallery.Images[0].MessageId, gallery.Images[0].AuthorId, gallery.Images[0].SentAt));
        Assert.Equal((first.Id, 40, 30), (gallery.Images[1].MessageId, gallery.Images[1].Image.Width, gallery.Images[1].Image.Height));
        Assert.Equal([alice.Id, bob.Id], gallery.Users.Select(u => u.Id).Order());
        Assert.False(gallery.HasMore);
        Assert.DoesNotContain(gallery.Images, i => i.Image.Id == unsent.Id);

        var hidden = await eve.Client.GetAsync(new Uri($"/conversations/{group.Id}/images", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync(first.Id)).StatusCode);
        Assert.Equal([boat.Id], (await alice.GalleryAsync(group.Id)).Images.Select(i => i.Image.Id));
    }

    [Fact]
    public async Task Pages_never_split_the_images_of_a_message()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var sent = new List<Guid[]>();
        foreach (var count in new[] { 1, 3, 2 })
        {
            var ids = new Guid[count];
            for (var i = 0; i < count; i++)
            {
                ids[i] = (await alice.UploadAsync($"photo{i}.png", TestImages.Png(8, 8))).Id;
            }

            await alice.SendFilesAsync(conversation.Id, "", ids);
            sent.Add(ids);
        }

        // Newest message first: 2 images, then 3, then 1. A limit of 3 cuts into the second message, which is
        // finished instead.
        var page = await bob.GalleryAsync(conversation.Id, "?limit=3");
        Assert.Equal([.. sent[2], .. sent[1]], page.Images.Select(i => i.Image.Id));
        Assert.True(page.HasMore);

        var older = await bob.GalleryAsync(conversation.Id, $"?limit=3&before={page.Images[^1].MessageId}");
        Assert.Equal(sent[0], older.Images.Select(i => i.Image.Id));
        Assert.False(older.HasMore);

        var exact = await bob.GalleryAsync(conversation.Id, "?limit=5");
        Assert.Equal(5, exact.Images.Count);
        Assert.True(exact.HasMore);
    }
}
