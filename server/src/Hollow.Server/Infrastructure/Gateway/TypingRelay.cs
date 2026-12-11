using System.Collections.Concurrent;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Queries;

namespace Hollow.Server.Infrastructure.Gateway;

/// <summary>
/// Passes on that a user is typing in a conversation to its other members. Nothing is stored: clients show it for a
/// few seconds after the last signal. Signals from non-members are ignored, and so are signals that come sooner
/// than <see cref="MinInterval"/> after the previous one for the same conversation.
/// </summary>
public sealed class TypingRelay(ConnectionRegistry registry, IServiceScopeFactory scopes)
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Past this many entries, the ones older than <see cref="MinInterval"/> are dropped.
    /// </summary>
    private const int PruneAbove = 1000;

    private readonly ConcurrentDictionary<(Guid UserId, Guid ConversationId), DateTimeOffset> _lastRelayed = new();

    public async Task StartedAsync(Guid userId, Guid conversationId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var key = (userId, conversationId);
        if (_lastRelayed.TryGetValue(key, out var last) && now - last < MinInterval)
        {
            return;
        }

        _lastRelayed[key] = now;
        Prune(now);

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HollowDbContext>();
        var memberIds = await db.MemberIdsAsync(conversationId, ct);
        if (!memberIds.Contains(userId))
        {
            return;
        }

        await registry.SendToUsersAsync(
            memberIds.Where(id => id != userId),
            GatewayEnvelope.Create(GatewayEvents.TypingStarted, new TypingData(conversationId, userId)),
            ct);
    }

    private void Prune(DateTimeOffset now)
    {
        if (_lastRelayed.Count <= PruneAbove)
        {
            return;
        }

        foreach (var (key, at) in _lastRelayed)
        {
            if (now - at >= MinInterval)
            {
                _lastRelayed.TryRemove(key, out _);
            }
        }
    }
}
