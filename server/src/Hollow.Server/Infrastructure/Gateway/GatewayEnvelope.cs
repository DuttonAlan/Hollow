using System.Text.Json;
using System.Text.Json.Serialization;
using Hollow.Server.Contracts;

namespace Hollow.Server.Infrastructure.Gateway;

/// <summary>
/// Every gateway frame, in both directions: <c>{ "type": "...", "data": { ... } }</c>.
/// See docs/reference/protocol.md.
/// </summary>
public sealed record GatewayEnvelope(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("data")] JsonElement? Data = null)
{
    public static readonly JsonSerializerOptions JsonOptions = HollowJson.Configure(new(JsonSerializerDefaults.Web));

    public static GatewayEnvelope Create<T>(string type, T data) =>
        new(type, JsonSerializer.SerializeToElement(data, JsonOptions));

    public T? DataAs<T>() => Data is { } d ? d.Deserialize<T>(JsonOptions) : default;
}

/// <summary>
/// Event type names. Keep in sync with docs/reference/protocol.md and the client.
/// </summary>
public static class GatewayEvents
{
    // Server → client
    public const string Hello = "hello";
    public const string Ready = "ready";
    public const string ConversationCreated = "conversation.created";
    public const string ConversationUpdated = "conversation.updated";
    public const string MemberAdded = "member.added";
    public const string MemberRemoved = "member.removed";
    public const string MessageCreated = "message.created";
    public const string MessageUpdated = "message.updated";
    public const string MessageDeleted = "message.deleted";
    public const string ReactionAdded = "reaction.added";
    public const string ReactionRemoved = "reaction.removed";
    public const string MessagePinned = "message.pinned";
    public const string MessageUnpinned = "message.unpinned";
    public const string TypingStarted = "typing.started";
    public const string CallStarted = "call.started";
    public const string CallParticipantJoined = "call.participant_joined";
    public const string CallParticipantLeft = "call.participant_left";
    public const string CallUpdated = "call.updated";
    public const string CallEnded = "call.ended";
    public const string PresenceUpdated = "presence.updated";
    public const string UserCreated = "user.created";
    public const string UserUpdated = "user.updated";
    public const string PinUpdated = "pin.updated";
    public const string EmojiCreated = "emoji.created";
    public const string EmojiDeleted = "emoji.deleted";
    public const string SoundCreated = "sound.created";
    public const string SoundDeleted = "sound.deleted";
    public const string SoundPlayed = "sound.played";
    public const string Pong = "pong";
    public const string Error = "error";

    // Client → server
    public const string Ping = "ping";
    public const string TypingStart = "typing.start";
    public const string SoundPlay = "sound.play";
}

public sealed record HelloData(Guid ConnectionId, int HeartbeatIntervalMs);

public sealed record ReadyData(
    CurrentUserDto User,
    IReadOnlyList<ConversationDto> Conversations,
    IReadOnlyList<CallDto> Calls,
    IReadOnlyList<Guid> OnlineUserIds,
    IReadOnlyList<UserDto> Users,
    IReadOnlyList<Guid> PinnedUserIds,
    IReadOnlyList<CustomEmojiDto> Emoji,
    IReadOnlyList<SoundDto> Sounds,
    long MaxAttachmentBytes);

public sealed record MemberAddedData(Guid ConversationId, UserDto Member);

public sealed record MemberRemovedData(Guid ConversationId, Guid UserId);

public sealed record MessageDeletedData(Guid ConversationId, Guid Id);

public sealed record ReactionData(Guid ConversationId, Guid MessageId, Guid UserId, string Emoji);

/// <summary>
/// A message was pinned (with <see cref="Pin"/>) or unpinned (without).
/// </summary>
public sealed record MessagePinData(Guid ConversationId, Guid MessageId, PinDto? Pin);

public sealed record TypingStartData(Guid ConversationId);

public sealed record TypingData(Guid ConversationId, Guid UserId);

public sealed record CallParticipantData(Guid UserId, CallDto Call);

public sealed record CallEndedData(Guid Id, Guid ConversationId);

public sealed record PresenceData(Guid UserId, bool IsOnline);

public sealed record PinData(Guid UserId, bool IsPinned);

/// <summary>
/// Something with this ID was deleted.
/// </summary>
public sealed record DeletedData(Guid Id);

public sealed record SoundPlayData(Guid ConversationId, Guid SoundId);

public sealed record SoundPlayedData(Guid ConversationId, Guid SoundId, Guid UserId);

public sealed record ErrorData(string Code, string Message);
