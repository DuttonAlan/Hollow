namespace Hollow.Server.Contracts;

/// <summary>
/// What a client needs to join a call: LiveKit's address and a token for the conversation's room.
/// </summary>
public sealed record CallTokenDto(string Url, string Token);

/// <summary>
/// A running call. <see cref="ParticipantIds"/> are in the order they joined, <see cref="ScreenSharerIds"/> in the
/// order they started sharing.
/// </summary>
public sealed record CallDto(
    Guid Id,
    Guid ConversationId,
    Guid StartedBy,
    DateTimeOffset StartedAt,
    IReadOnlyList<Guid> ParticipantIds,
    IReadOnlyList<Guid> ScreenSharerIds);
