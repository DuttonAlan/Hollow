using System.Net.Http.Json;
using Hollow.Server.Contracts;

namespace Hollow.Server.Tests;

/// <summary>
/// The API calls most tests need, as the given user. Each one fails the test if the server refuses it.
/// </summary>
public static class TestApi
{
    public static Task<ConversationDto> OpenDirectAsync(this TestUser user, TestUser other) =>
        ReadAsync<ConversationDto>(user.Client.PostAsJsonAsync("/conversations/direct", new CreateDirectRequest(other.Id)));

    public static Task<ConversationDto> CreateGroupAsync(this TestUser user, string name, params TestUser[] members) =>
        ReadAsync<ConversationDto>(user.Client.PostAsJsonAsync(
            "/conversations/group", new CreateGroupRequest(name, [.. members.Select(m => m.Id)])));

    public static Task<MessageDto> SendAsync(this TestUser user, Guid conversationId, string content) =>
        ReadAsync<MessageDto>(user.Client.PostAsJsonAsync(
            $"/conversations/{conversationId}/messages", new SendMessageRequest(content, null)));

    public static Task<HttpResponseMessage> TryReplyAsync(this TestUser user, Guid conversationId, Guid replyToId, string content) =>
        user.Client.PostAsJsonAsync(
            $"/conversations/{conversationId}/messages", new SendMessageRequest(content, null, ReplyToId: replyToId));

    public static Task<MessageDto> ReplyAsync(this TestUser user, Guid conversationId, Guid replyToId, string content) =>
        ReadAsync<MessageDto>(user.TryReplyAsync(conversationId, replyToId, content));

    public static Task<HttpResponseMessage> ReactAsync(this TestUser user, Guid messageId, string emoji) =>
        user.Client.PutAsync(new Uri($"/messages/{messageId}/reactions/{Uri.EscapeDataString(emoji)}", UriKind.Relative), null);

    public static Task<HttpResponseMessage> UnreactAsync(this TestUser user, Guid messageId, string emoji) =>
        user.Client.DeleteAsync(new Uri($"/messages/{messageId}/reactions/{Uri.EscapeDataString(emoji)}", UriKind.Relative));

    public static Task<HttpResponseMessage> PinAsync(this TestUser user, Guid messageId) =>
        user.Client.PutAsync(new Uri($"/messages/{messageId}/pin", UriKind.Relative), null);

    public static Task<HttpResponseMessage> UnpinAsync(this TestUser user, Guid messageId) =>
        user.Client.DeleteAsync(new Uri($"/messages/{messageId}/pin", UriKind.Relative));

    public static Task<PinnedMessages> PinsAsync(this TestUser user, Guid conversationId) =>
        ReadAsync<PinnedMessages>(user.Client.GetAsync(new Uri($"/conversations/{conversationId}/pins", UriKind.Relative)));

    public static Task<GalleryPage> GalleryAsync(this TestUser user, Guid conversationId, string query = "") =>
        ReadAsync<GalleryPage>(user.Client.GetAsync(new Uri($"/conversations/{conversationId}/images{query}", UriKind.Relative)));

    public static Task<HttpResponseMessage> TrySearchAsync(this TestUser user, string query, string options = "") =>
        user.Client.GetAsync(new Uri($"/search/messages?q={Uri.EscapeDataString(query)}{options}", UriKind.Relative));

    /// <summary>
    /// The contents of the matching messages, newest first.
    /// </summary>
    public static async Task<List<string>> SearchAsync(this TestUser user, string query, string options = "") =>
        [.. (await ReadAsync<SearchResults>(user.TrySearchAsync(query, options))).Messages.Select(m => m.Content)];

    public static Task<HttpResponseMessage> TrySendFilesAsync(
        this TestUser user, Guid conversationId, string content, params Guid[] attachmentIds) =>
        user.Client.PostAsJsonAsync(
            $"/conversations/{conversationId}/messages", new SendMessageRequest(content, null, attachmentIds));

    public static Task<MessageDto> SendFilesAsync(
        this TestUser user, Guid conversationId, string content, params Guid[] attachmentIds) =>
        ReadAsync<MessageDto>(user.TrySendFilesAsync(conversationId, content, attachmentIds));

    public static async Task<HttpResponseMessage> TryUploadAsync(this TestUser user, string fileName, byte[] content)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", fileName } };
        return await user.Client.PostAsync(new Uri("/attachments", UriKind.Relative), form);
    }

    public static Task<AttachmentDto> UploadAsync(this TestUser user, string fileName, byte[] content) =>
        ReadAsync<AttachmentDto>(user.TryUploadAsync(fileName, content));

    public static async Task<List<ConversationDto>> ListAsync(this TestUser user) =>
        (await user.Client.GetFromJsonAsync<List<ConversationDto>>("/conversations", TestJson.Options))!;

    public static async Task<MessagePage> PageAsync(this TestUser user, Guid conversationId, string query = "") =>
        (await user.Client.GetFromJsonAsync<MessagePage>($"/conversations/{conversationId}/messages{query}", TestJson.Options))!;

    public static Task<HttpResponseMessage> MarkReadAsync(this TestUser user, Guid conversationId, Guid messageId) =>
        user.Client.PostAsJsonAsync($"/conversations/{conversationId}/read", new MarkReadRequest(messageId));

    public static Task<HttpResponseMessage> SetMutedAsync(this TestUser user, Guid conversationId, bool muted) =>
        user.Client.PostAsJsonAsync($"/conversations/{conversationId}/mute", new MuteRequest(muted));

    public static Task<HttpResponseMessage> SetHiddenAsync(this TestUser user, Guid conversationId, bool hidden) =>
        user.Client.PostAsJsonAsync($"/conversations/{conversationId}/hide", new HideRequest(hidden));

    public static Task<HttpResponseMessage> AddMembersAsync(this TestUser user, Guid conversationId, params Guid[] memberIds) =>
        user.Client.PostAsJsonAsync($"/conversations/{conversationId}/members", new AddMembersRequest(memberIds));

    public static Task<HttpResponseMessage> RemoveMemberAsync(this TestUser user, Guid conversationId, Guid memberId) =>
        user.Client.DeleteAsync(new Uri($"/conversations/{conversationId}/members/{memberId}", UriKind.Relative));

    public static Task<HttpResponseMessage> RenameAsync(this TestUser user, Guid conversationId, string name) =>
        user.Client.PatchAsJsonAsync($"/conversations/{conversationId}", new RenameGroupRequest(name));

    public static Task<HttpResponseMessage> EditAsync(this TestUser user, Guid messageId, string content) =>
        user.Client.PatchAsJsonAsync($"/messages/{messageId}", new EditMessageRequest(content));

    public static Task<HttpResponseMessage> DeleteAsync(this TestUser user, Guid messageId) =>
        user.Client.DeleteAsync(new Uri($"/messages/{messageId}", UriKind.Relative));

    public static Task<HttpResponseMessage> TryGetCallTokenAsync(this TestUser user, Guid conversationId) =>
        user.Client.PostAsync(new Uri($"/conversations/{conversationId}/call/token", UriKind.Relative), null);

    public static Task<HttpResponseMessage> TrySetStatusAsync(this TestUser user, SetStatusRequest request) =>
        user.Client.PutAsJsonAsync("/users/me/status", request);

    public static Task<CurrentUserDto> SetStatusAsync(this TestUser user, SetStatusRequest request) =>
        ReadAsync<CurrentUserDto>(user.TrySetStatusAsync(request));

    /// <summary>
    /// Uploads a picture for the user, or with <paramref name="groupId"/> for that group.
    /// </summary>
    public static async Task<HttpResponseMessage> TrySetAvatarAsync(
        this TestUser user, byte[] content, (int X, int Y, int Size)? crop = null, Guid? groupId = null)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", "picture.png" } };
        if (crop is { } c)
        {
            form.Add(new StringContent($"{c.X}"), "cropX");
            form.Add(new StringContent($"{c.Y}"), "cropY");
            form.Add(new StringContent($"{c.Size}"), "cropSize");
        }

        var path = groupId is { } id ? $"/conversations/{id}/avatar" : "/users/me/avatar";
        return await user.Client.PutAsync(new Uri(path, UriKind.Relative), form);
    }

    public static async Task<HttpResponseMessage> TryCreateEmojiAsync(
        this TestUser user, string name, byte[] content, string fileName = "emoji.png")
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", fileName }, { new StringContent(name), "name" } };
        return await user.Client.PostAsync(new Uri("/emoji", UriKind.Relative), form);
    }

    public static Task<CustomEmojiDto> CreateEmojiAsync(this TestUser user, string name, byte[] content) =>
        ReadAsync<CustomEmojiDto>(user.TryCreateEmojiAsync(name, content));

    public static async Task<HttpResponseMessage> TryCreateSoundAsync(
        this TestUser user, string name, byte[] content, string? emoji = null)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", "sound.wav" }, { new StringContent(name), "name" } };
        if (emoji is not null)
        {
            form.Add(new StringContent(emoji), "emoji");
        }

        return await user.Client.PostAsync(new Uri("/sounds", UriKind.Relative), form);
    }

    public static Task<SoundDto> CreateSoundAsync(this TestUser user, string name, byte[] content, string? emoji = null) =>
        ReadAsync<SoundDto>(user.TryCreateSoundAsync(name, content, emoji));

    public static async Task<T> ReadAsync<T>(Task<HttpResponseMessage> request)
    {
        var response = await request;
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(TestJson.Options))!;
    }
}
