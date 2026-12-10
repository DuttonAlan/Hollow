using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hollow.Server.Gateway;

/// <summary>
/// Every gateway frame, in both directions: <c>{ "type": "...", "data": { ... } }</c>.
/// See docs/protocol.md.
/// </summary>
public sealed record GatewayEnvelope(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("data")] JsonElement? Data = null)
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static GatewayEnvelope Create<T>(string type, T data) =>
        new(type, JsonSerializer.SerializeToElement(data, JsonOptions));

    public T? DataAs<T>() => Data is { } d ? d.Deserialize<T>(JsonOptions) : default;
}

/// <summary>Event type names. Keep in sync with docs/protocol.md and the client.</summary>
public static class GatewayEvents
{
    // Server → client
    public const string Hello = "hello";
    public const string Pong = "pong";
    public const string Error = "error";

    // Client → server
    public const string Ping = "ping";
}

public sealed record HelloData(Guid ConnectionId, int HeartbeatIntervalMs);

public sealed record ErrorData(string Code, string Message);
