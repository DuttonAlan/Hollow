using System.Collections.Concurrent;

namespace Hollow.Server.Infrastructure.Gateway;

/// <summary>
/// Tracks open gateway connections per user, so events can be pushed to every device of a user.
/// </summary>
public sealed partial class ConnectionRegistry(ILogger<ConnectionRegistry> logger)
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, GatewayConnection>> _byUser = new();

    public void Add(GatewayConnection connection)
    {
        var connections = _byUser.GetOrAdd(connection.UserId, _ => new());
        connections[connection.Id] = connection;
    }

    public void Remove(GatewayConnection connection)
    {
        if (!_byUser.TryGetValue(connection.UserId, out var connections))
        {
            return;
        }

        connections.TryRemove(connection.Id, out _);

        // Drop the user entry once empty. Only removes if it is still the same (empty) dictionary.
        if (connections.IsEmpty)
        {
            _byUser.TryRemove(new KeyValuePair<Guid, ConcurrentDictionary<Guid, GatewayConnection>>(connection.UserId, connections));
        }
    }

    public IReadOnlyCollection<GatewayConnection> GetConnections(Guid userId) =>
        _byUser.TryGetValue(userId, out var connections) ? [.. connections.Values] : [];

    public bool IsOnline(Guid userId) => _byUser.TryGetValue(userId, out var c) && !c.IsEmpty;

    public int ConnectionCount => _byUser.Values.Sum(c => c.Count);

    /// <summary>
    /// Sends an event to all connections of the given users. Failures on one socket don't affect others.
    /// </summary>
    public async Task SendToUsersAsync(IEnumerable<Guid> userIds, GatewayEnvelope envelope, CancellationToken ct = default)
    {
        var targets = userIds.Distinct().SelectMany(GetConnections);
        await Task.WhenAll(targets.Select(c => TrySendAsync(c, envelope, ct)));
    }

    public Task SendToUserAsync(Guid userId, GatewayEnvelope envelope, CancellationToken ct = default) =>
        SendToUsersAsync([userId], envelope, ct);

    /// <summary>
    /// Sends an event to every connection.
    /// </summary>
    public Task SendToEveryoneAsync(GatewayEnvelope envelope, CancellationToken ct = default) =>
        SendToUsersAsync(_byUser.Keys, envelope, ct);

    /// <summary>
    /// Sends an event to every connection except the given user's own.
    /// </summary>
    public Task SendToOthersAsync(Guid userId, GatewayEnvelope envelope, CancellationToken ct = default) =>
        SendToUsersAsync(_byUser.Keys.Where(id => id != userId), envelope, ct);

    private async Task TrySendAsync(GatewayConnection connection, GatewayEnvelope envelope, CancellationToken ct)
    {
        try
        {
            await connection.SendAsync(envelope, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogSendFailed(logger, ex, connection.Id, envelope.Type);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to send {EventType} to connection {ConnectionId}")]
    private static partial void LogSendFailed(ILogger logger, Exception ex, Guid connectionId, string eventType);
}
