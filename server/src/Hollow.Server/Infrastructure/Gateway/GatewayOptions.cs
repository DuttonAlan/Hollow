namespace Hollow.Server.Infrastructure.Gateway;

public sealed class GatewayOptions
{
    public const string Section = "Gateway";

    /// <summary>
    /// How often the client should send an application-level <c>ping</c>.
    /// </summary>
    public int HeartbeatIntervalSeconds { get; set; } = 30;

    /// <summary>
    /// Interval for WebSocket protocol-level ping frames sent by the server.
    /// </summary>
    public int KeepAliveIntervalSeconds { get; set; } = 20;

    /// <summary>
    /// Close the socket if no pong arrives within this time after a protocol ping.
    /// </summary>
    public int KeepAliveTimeoutSeconds { get; set; } = 20;

    /// <summary>
    /// How long after their last connection closed a user still counts as online. Covers reconnecting.
    /// </summary>
    public int OfflineDelaySeconds { get; set; } = 10;

    /// <summary>
    /// Largest accepted incoming frame (after reassembly).
    /// </summary>
    public int MaxMessageBytes { get; set; } = 64 * 1024;
}
