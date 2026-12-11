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

public sealed record LiveKitParticipant(string? Sid, string? Identity, string? State, long JoinedAt)
{
    /// <summary>
    /// Media is connected. LiveKit sends <c>participant_joined</c> at the same point.
    /// </summary>
    [JsonIgnore]
    public bool IsActive => State == "ACTIVE";
}

public sealed record LiveKitWebhook(string? Event, LiveKitRoom? Room, LiveKitParticipant? Participant)
{
    public const string ParticipantJoined = "participant_joined";
    public const string ParticipantLeft = "participant_left";
    public const string RoomFinished = "room_finished";
}
