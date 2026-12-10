using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hollow.Server.Tests;

public sealed class AttachmentTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    private static readonly byte[] Text = "hello file"u8.ToArray();

    [Fact]
    public async Task Files_are_sent_with_a_message_in_the_given_order()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        var first = await alice.UploadAsync("first.txt", Text);
        var second = await alice.UploadAsync("second.png", TestImages.Png(40, 30));

        var message = await alice.SendFilesAsync(conversation.Id, "", second.Id, first.Id);

        AttachmentDto[] expected = [second, first];
        Assert.Equal("", message.Content);
        Assert.Equal(expected, message.Attachments);
        Assert.Equal(("first.txt", "text/plain", (long)Text.Length), (first.FileName, first.ContentType, first.SizeBytes));
        Assert.Null(first.Width);
        Assert.Equal(("image/png", 40, 30), (second.ContentType, second.Width, second.Height));
        Assert.Equal(expected, (await bobSocket.ExpectAsync<MessageDto>(GatewayEvents.MessageCreated)).Attachments);
        Assert.Equal(expected, Assert.Single((await bob.PageAsync(conversation.Id)).Messages).Attachments);
        Assert.Equal(expected, Assert.Single(await bob.ListAsync()).LastMessage!.Attachments);
    }

    [Fact]
    public async Task Only_members_can_open_files()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Files", bob);
        var image = await alice.UploadAsync("a.png", TestImages.Png(40, 30));

        // Before it is sent, only the uploader can.
        await AssertAccessAsync(alice, image.Id, HttpStatusCode.OK);
        await AssertAccessAsync(bob, image.Id, HttpStatusCode.NotFound);

        await alice.SendFilesAsync(group.Id, "look", image.Id);
        await AssertAccessAsync(alice, image.Id, HttpStatusCode.OK);
        await AssertAccessAsync(bob, image.Id, HttpStatusCode.OK);
        await AssertAccessAsync(eve, image.Id, HttpStatusCode.NotFound);

        await alice.RemoveMemberAsync(group.Id, bob.Id);
        await AssertAccessAsync(bob, image.Id, HttpStatusCode.NotFound);

        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(anonymous, $"/attachments/{image.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(anonymous, $"/attachments/{image.Id}/thumbnail")).StatusCode);
    }

    [Fact]
    public async Task Images_lose_their_metadata_and_get_a_thumbnail()
    {
        using var alice = await factory.CreateUserAsync();
        var image = await alice.UploadAsync("photo.jpg", TestImages.Jpeg(1200, 600, orientation: 6));
        Assert.Equal((600, 1200), (image.Width, image.Height));

        var original = await GetAsync(alice.Client, $"/attachments/{image.Id}");
        var bytes = await original.Content.ReadAsByteArrayAsync();
        Assert.Equal(image.SizeBytes, bytes.Length);
        Assert.DoesNotContain(TestImages.Secret, Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
        AssertHeaders(original, "image/jpeg", "inline", "photo.jpg");

        AssertHeaders(await GetAsync(alice.Client, $"/attachments/{image.Id}/thumbnail"), "image/webp", "inline", "photo.webp");
    }

    [Fact]
    public async Task Files_that_could_run_in_a_browser_are_only_offered_for_saving()
    {
        using var alice = await factory.CreateUserAsync();
        var html = await alice.UploadAsync("Ünsafe.html", "<script>alert(1)</script>"u8.ToArray());
        var fake = await alice.UploadAsync("fake.png", Text);

        AssertHeaders(await GetAsync(alice.Client, $"/attachments/{html.Id}"), "text/html", "attachment", "Ünsafe.html");
        AssertHeaders(await GetAsync(alice.Client, $"/attachments/{fake.Id}"), "image/png", "attachment", "fake.png");
        Assert.Null(fake.Width);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(alice.Client, $"/attachments/{fake.Id}/thumbnail")).StatusCode);
    }

    [Fact]
    public async Task Damaged_images_and_large_files_are_refused()
    {
        using var alice = await factory.CreateUserAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TryUploadAsync("a.png", TestImages.Png(40, 30)[..60])).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await alice.TryUploadAsync("a.bin", new byte[HollowFactory.MaxFileBytes])).StatusCode);
        Assert.Equal(
            HttpStatusCode.RequestEntityTooLarge,
            (await alice.TryUploadAsync("a.bin", new byte[HollowFactory.MaxFileBytes + 1])).StatusCode);
        Assert.False((await alice.TryUploadAsync("a.bin", new byte[HollowFactory.MaxFileBytes * 2])).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Download_links_work_without_a_token_until_they_expire()
    {
        using var alice = await factory.CreateUserAsync();
        using var anonymous = factory.CreateClient();
        var file = await alice.UploadAsync("notes.txt", Text);
        var other = await alice.UploadAsync("other.txt", Text);

        var link = await TestApi.ReadAsync<DownloadLinkDto>(
            alice.Client.PostAsync(new Uri($"/attachments/{file.Id}/link", UriKind.Relative), null));
        var response = await GetAsync(anonymous, link.Url);
        Assert.Equal(Text, await response.Content.ReadAsByteArrayAsync());
        AssertHeaders(response, "text/plain", "attachment", "notes.txt");

        var expired = factory.Services.GetRequiredService<DownloadLinks>().Create(file.Id, DateTimeOffset.UtcNow.AddSeconds(-1));
        string[] invalid =
        [
            expired.Url,
            expired.Url.Replace("expires=", "expires=9", StringComparison.Ordinal),
            link.Url.Replace($"{file.Id}", $"{other.Id}", StringComparison.Ordinal),
            $"/attachments/{file.Id}/download",
        ];
        foreach (var url in invalid)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(anonymous, url)).StatusCode);
        }
    }

    [Fact]
    public async Task Unchanged_files_are_not_sent_again_and_parts_can_be_requested()
    {
        using var alice = await factory.CreateUserAsync();
        var file = await alice.UploadAsync("notes.txt", Text);
        var tag = (await GetAsync(alice.Client, $"/attachments/{file.Id}")).Headers.ETag!;

        using var again = new HttpRequestMessage(HttpMethod.Get, $"/attachments/{file.Id}");
        again.Headers.IfNoneMatch.Add(tag);
        Assert.Equal(HttpStatusCode.NotModified, (await alice.Client.SendAsync(again)).StatusCode);

        using var part = new HttpRequestMessage(HttpMethod.Get, $"/attachments/{file.Id}");
        part.Headers.Range = new RangeHeaderValue(6, 9);
        var partial = await alice.Client.SendAsync(part);
        Assert.Equal(HttpStatusCode.PartialContent, partial.StatusCode);
        Assert.Equal("file", await partial.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Only_own_unsent_files_can_be_sent()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var bobs = await bob.UploadAsync("bob.txt", Text);
        var sent = await alice.UploadAsync("sent.txt", Text);
        await alice.SendFilesAsync(conversation.Id, "", sent.Id);
        var unsent = await alice.UploadAsync("unsent.txt", Text);

        foreach (var id in new[] { bobs.Id, sent.Id, Guid.Empty })
        {
            var response = await alice.TrySendFilesAsync(conversation.Id, "hi", unsent.Id, id);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        var tooMany = Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendFilesAsync(conversation.Id, "hi", tooMany)).StatusCode);

        // The refused messages weren't saved and left the file unsent.
        Assert.Single((await alice.PageAsync(conversation.Id)).Messages);
        Assert.Single((await alice.SendFilesAsync(conversation.Id, "", unsent.Id)).Attachments);
    }

    [Fact]
    public async Task The_text_of_a_message_with_files_can_be_removed()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var file = await alice.UploadAsync("a.txt", Text);
        var message = await alice.SendFilesAsync(conversation.Id, "text", file.Id);

        var edited = await TestApi.ReadAsync<MessageDto>(alice.EditAsync(message.Id, ""));

        Assert.Equal("", edited.Content);
        Assert.Equal(file, Assert.Single(edited.Attachments));
    }

    private static async Task AssertAccessAsync(TestUser user, Guid id, HttpStatusCode expected)
    {
        Assert.Equal(expected, (await GetAsync(user.Client, $"/attachments/{id}")).StatusCode);
        Assert.Equal(expected, (await GetAsync(user.Client, $"/attachments/{id}/thumbnail")).StatusCode);
        Assert.Equal(expected, (await user.Client.PostAsync(new Uri($"/attachments/{id}/link", UriKind.Relative), null)).StatusCode);
    }

    private static void AssertHeaders(HttpResponseMessage response, string contentType, string disposition, string fileName)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(disposition, response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(fileName, response.Content.Headers.ContentDisposition.FileNameStar);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string url) =>
        client.GetAsync(new Uri(url, UriKind.Relative));
}

/// <summary>
/// Has its own storage folder, so the tests can count the files in it.
/// </summary>
public sealed class AttachmentCleanupTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Files_are_deleted_with_their_message_group_or_when_they_stay_unsent()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Files", bob);
        var first = await alice.UploadAsync("first.png", TestImages.Png(40, 30));
        var second = await alice.UploadAsync("second.txt", "text"u8.ToArray());
        var message = await alice.SendFilesAsync(group.Id, "", first.Id);
        await alice.SendFilesAsync(group.Id, "", second.Id);
        Assert.Equal(3, factory.StoredFiles().Length);

        await alice.DeleteAsync(message.Id);
        Assert.Single(factory.StoredFiles());

        await alice.RemoveMemberAsync(group.Id, bob.Id);
        await alice.RemoveMemberAsync(group.Id, alice.Id);
        Assert.Empty(factory.StoredFiles());

        var direct = await alice.OpenDirectAsync(bob);
        var sent = await alice.UploadAsync("sent.txt", "text"u8.ToArray());
        await alice.SendFilesAsync(direct.Id, "", sent.Id);
        await alice.UploadAsync("unsent.txt", "text"u8.ToArray());
        await using var scope = factory.Services.CreateAsyncScope();
        var cleaner = scope.ServiceProvider.GetRequiredService<AttachmentCleaner>();

        await cleaner.DeleteUnsentAsync(DateTimeOffset.UtcNow.AddHours(-1), CancellationToken.None);
        Assert.Equal(2, factory.StoredFiles().Length);

        await cleaner.DeleteUnsentAsync(DateTimeOffset.UtcNow.AddMinutes(1), CancellationToken.None);
        Assert.Single(factory.StoredFiles());
        Assert.Equal([sent.Id], await factory.WithDbAsync(db => db.Attachments.Select(a => a.Id).ToListAsync()));
    }
}
