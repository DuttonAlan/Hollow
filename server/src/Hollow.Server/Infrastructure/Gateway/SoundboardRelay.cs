using System.Collections.Concurrent;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.LiveKit;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Infrastructure.Gateway;

/// <summary>
/// Passes on that someone in a call played a sound of the soundboard to the others in it, whose clients play it
/// themselves. Nothing is stored. Requests from users who aren't in the call, for sounds that don't exist, or sooner
/// than <see cref="MinInterval"/> after the user's previous sound are ignored.
/// </summary>
public sealed class SoundboardRelay(ConnectionRegistry registry, CallRegistry calls, IServiceScopeFactory scopes)
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Past this many entries, the ones older than <see cref="MinInterval"/> are dropped.
    /// </summary>
    private const int PruneAbove = 1000;

    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _lastPlayed = new();

    public async Task PlayAsync(Guid userId, Guid conversationId, Guid soundId, CancellationToken ct)
    {
        if (calls.Find(conversationId) is not { } call || !call.ParticipantIds.Contains(userId))
        {
            return;
        }

        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HollowDbContext>();
            if (!await db.Sounds.AnyAsync(s => s.Id == soundId, ct))
            {
                return;
            }
        }

        var now = DateTimeOffset.UtcNow;
        if (_lastPlayed.TryGetValue(userId, out var last) && now - last < MinInterval)
        {
            return;
        }

        _lastPlayed[userId] = now;
        Prune(now);

        await registry.SendToUsersAsync(
            call.ParticipantIds.Where(id => id != userId),
            GatewayEnvelope.Create(GatewayEvents.SoundPlayed, new SoundPlayedData(conversationId, soundId, userId)),
            ct);
    }

    private void Prune(DateTimeOffset now)
    {
        if (_lastPlayed.Count <= PruneAbove)
        {
            return;
        }

        foreach (var (key, at) in _lastPlayed)
        {
            if (now - at >= MinInterval)
            {
                _lastPlayed.TryRemove(key, out _);
            }
        }
    }
}
