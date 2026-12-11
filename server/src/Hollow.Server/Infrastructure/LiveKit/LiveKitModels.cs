using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hollow.Server.Infrastructure.LiveKit;

/// <summary>
/// The parts of LiveKit's JSON this server reads. The API answers in snake_case and webhooks come in camelCase.
/// Both write 64-bit numbers as strings.
/// </summary>
public static class LiveKitJson
{
    public static readonly JsonSerializerOptions Api = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static readonly JsonSerializerOptions Webhook = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };
}

public sealed record LiveKitRoom(string? Name, long CreationTime);

public sealed record LiveKitParticipant(
    string? Sid, string? Identity, string? State, long JoinedAt, IReadOnlyList<LiveKitTrack>? Tracks = null)
{
    /// <summary>
    /// Media is connected. LiveKit sends <c>participant_joined</c> at the same point.
    /// </summary>
    [JsonIgnore]
    public bool IsActive => State == "ACTIVE";
}

/// <summary>
/// A published track. <see cref="Source"/> is the name of LiveKit's <c>TrackSource</c>, or its number.
/// </summary>
public sealed record LiveKitTrack(string? Sid, JsonElement? Source)
{
    private const int ScreenShareSource = 3;

    /// <summary>
    /// The video of a shared screen, not its audio.
    /// </summary>
    [JsonIgnore]
    public bool IsScreenShare => Source switch
    {
        { ValueKind: JsonValueKind.String } s => s.GetString() == "SCREEN_SHARE",
        { ValueKind: JsonValueKind.Number } n => n.TryGetInt32(out var value) && value == ScreenShareSource,
        _ => false,
    };
}

public sealed record LiveKitWebhook(string? Event, LiveKitRoom? Room, LiveKitParticipant? Participant, LiveKitTrack? Track = null)
{
    public const string ParticipantJoined = "participant_joined";
    public const string ParticipantLeft = "participant_left";
    public const string TrackPublished = "track_published";
    public const string TrackUnpublished = "track_unpublished";
    public const string RoomFinished = "room_finished";
}
