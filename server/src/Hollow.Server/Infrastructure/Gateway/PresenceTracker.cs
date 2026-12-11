using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Infrastructure.Gateway;

/// <summary>
/// Who is online: everyone with an open gateway connection, and for a short while after their last one closed, so
/// reconnecting isn't announced. Changes are sent to everyone else from one queue, so they arrive in order.
/// </summary>
public sealed class PresenceTracker(ConnectionRegistry registry, IOptions<GatewayOptions> options) : BackgroundService
{
    private readonly Lock _lock = new();

    /// <summary>
    /// The users announced as online, each with the number of their latest connection.
    /// </summary>
    private readonly Dictionary<Guid, long> _online = [];
    private long _connections;

    private readonly Channel<PresenceData> _changes = Channel.CreateUnbounded<PresenceData>(new() { SingleReader = true });

    public IReadOnlyList<Guid> OnlineUserIds
    {
        get
        {
            lock (_lock)
            {
                return [.. _online.Keys];
            }
        }
    }

    /// <summary>
    /// Call after adding a connection to the registry.
    /// </summary>
    public void Connected(Guid userId)
    {
        lock (_lock)
        {
            var wasOnline = _online.ContainsKey(userId);
            _online[userId] = ++_connections;
            if (!wasOnline)
            {
                _changes.Writer.TryWrite(new PresenceData(userId, IsOnline: true));
            }
        }
    }

    /// <summary>
    /// Call after removing a connection from the registry.
    /// </summary>
    public void Disconnected(Guid userId)
    {
        lock (_lock)
        {
            if (!registry.IsOnline(userId) && _online.TryGetValue(userId, out var connection))
            {
                _ = GoOfflineLaterAsync(userId, connection);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var change in _changes.Reader.ReadAllAsync(stoppingToken))
        {
            await registry.SendToOthersAsync(
                change.UserId, GatewayEnvelope.Create(GatewayEvents.PresenceUpdated, change), stoppingToken);
        }
    }

    private async Task GoOfflineLaterAsync(Guid userId, long connection)
    {
        await Task.Delay(TimeSpan.FromSeconds(options.Value.OfflineDelaySeconds));
        lock (_lock)
        {
            // Another number means they were back in the meantime. If they left again, that has its own delay.
            if (!registry.IsOnline(userId) && _online.TryGetValue(userId, out var latest) && latest == connection)
            {
                _online.Remove(userId);
                _changes.Writer.TryWrite(new PresenceData(userId, IsOnline: false));
            }
        }
    }
}
