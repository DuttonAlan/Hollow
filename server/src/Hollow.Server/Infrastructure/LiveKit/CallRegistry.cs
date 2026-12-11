using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;

namespace Hollow.Server.Infrastructure.LiveKit;

public enum CallChangeKind
{
    Started,
    ParticipantJoined,
    ParticipantLeft,
    /// <summary>
    /// Someone started or stopped sharing a screen.
    /// </summary>
    Updated,
    Ended,
}

/// <summary>
/// Something that happened to a call, and the call after it. <see cref="UserId"/> is who joined or left.
/// </summary>
public sealed record CallChange(CallChangeKind Kind, CallDto Call, Guid? UserId = null);

/// <summary>
/// Someone in a LiveKit room. <see cref="Sid"/> is new for every connection, so it tells a user's old connection
/// from the one that replaced it.
/// </summary>
public sealed record CallParticipant(Guid UserId, string Sid);

/// <summary>
/// A screen a participant shares. <see cref="TrackSid"/> is new every time they start sharing.
/// </summary>
public sealed record ScreenShare(CallParticipant Participant, string TrackSid);

public sealed record CallSnapshot(
    DateTimeOffset StartedAt, IReadOnlyList<CallParticipant> Participants, IReadOnlyList<ScreenShare> Screens);

/// <summary>
/// The running calls, one per conversation at most, and who shares a screen in them. Kept in memory only: LiveKit's
/// rooms are the source of truth. A call starts when the first participant joins and ends when the last one leaves.
/// </summary>
public sealed class CallRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Entry> _calls = [];
    private long _version;

    /// <summary>
    /// Goes up with every change. See <see cref="Reconcile"/>.
    /// </summary>
    public long Version
    {
        get
        {
            lock (_lock)
            {
                return _version;
            }
        }
    }

    public CallDto? Find(Guid conversationId)
    {
        lock (_lock)
        {
            return _calls.TryGetValue(conversationId, out var entry) ? entry.ToDto() : null;
        }
    }

    /// <summary>
    /// Returns null if nothing changed for others, such as when a user's new connection replaces their old one.
    /// </summary>
    public CallChange? Join(Guid conversationId, CallParticipant participant)
    {
        lock (_lock)
        {
            _version++;
            return JoinLocked(conversationId, participant, DateTimeOffset.UtcNow);
        }
    }

    /// <summary>
    /// Returns null if the connection isn't the user's current one.
    /// </summary>
    public CallChange? Leave(Guid conversationId, CallParticipant participant)
    {
        lock (_lock)
        {
            _version++;
            return LeaveLocked(conversationId, participant);
        }
    }

    /// <summary>
    /// Returns null if the connection isn't in the call or already shares this screen.
    /// </summary>
    public CallChange? StartScreen(Guid conversationId, ScreenShare screen)
    {
        lock (_lock)
        {
            _version++;
            if (!_calls.TryGetValue(conversationId, out var entry)
                || !entry.Participants.Contains(screen.Participant)
                || entry.Screens.Contains(screen))
            {
                return null;
            }

            entry.Screens.RemoveAll(s => s.Participant.UserId == screen.Participant.UserId);
            entry.Screens.Add(screen);
            return new CallChange(CallChangeKind.Updated, entry.ToDto());
        }
    }

    /// <summary>
    /// Returns null if that screen wasn't shared.
    /// </summary>
    public CallChange? StopScreen(Guid conversationId, ScreenShare screen)
    {
        lock (_lock)
        {
            _version++;
            return _calls.TryGetValue(conversationId, out var entry) && entry.Screens.Remove(screen)
                ? new CallChange(CallChangeKind.Updated, entry.ToDto())
                : null;
        }
    }

    public CallChange? End(Guid conversationId)
    {
        lock (_lock)
        {
            _version++;
            return EndLocked(conversationId);
        }
    }

    /// <summary>
    /// Makes the calls match what LiveKit reported and returns the differences. Does nothing if a call changed since
    /// <paramref name="version"/>, read before asking LiveKit: the report may be older than that change.
    /// </summary>
    public IReadOnlyList<CallChange> Reconcile(IReadOnlyDictionary<Guid, CallSnapshot> actual, long version)
    {
        lock (_lock)
        {
            if (version != _version)
            {
                return [];
            }

            var changes = new List<CallChange?>();
            foreach (var conversationId in _calls.Keys.Except(actual.Keys).ToList())
            {
                changes.Add(EndLocked(conversationId));
            }

            foreach (var (conversationId, snapshot) in actual)
            {
                // Joins first, so a call whose participants all changed goes on instead of ending.
                foreach (var participant in snapshot.Participants)
                {
                    changes.Add(JoinLocked(conversationId, participant, snapshot.StartedAt));
                }

                if (!_calls.TryGetValue(conversationId, out var entry))
                {
                    continue;
                }

                foreach (var gone in entry.Participants.Except(snapshot.Participants).ToList())
                {
                    changes.Add(LeaveLocked(conversationId, gone));
                }

                // The participant may have left above, which ended the call.
                if (_calls.ContainsKey(conversationId))
                {
                    changes.Add(SetScreensLocked(entry, snapshot.Screens));
                }
            }

            var result = changes.OfType<CallChange>().ToList();
            if (result.Count > 0)
            {
                _version++;
            }

            return result;
        }
    }

    private CallChange? JoinLocked(Guid conversationId, CallParticipant participant, DateTimeOffset startedAt)
    {
        if (!_calls.TryGetValue(conversationId, out var entry))
        {
            entry = new Entry(Ids.New(), conversationId, participant.UserId, startedAt);
            entry.Participants.Add(participant);
            _calls.Add(conversationId, entry);
            return new CallChange(CallChangeKind.Started, entry.ToDto());
        }

        var i = entry.Participants.FindIndex(p => p.UserId == participant.UserId);
        if (i >= 0)
        {
            var replaced = entry.Participants[i];
            if (replaced == participant)
            {
                return null;
            }

            entry.Participants[i] = participant;
            // The new connection hasn't shared anything yet.
            return entry.Screens.RemoveAll(s => s.Participant == replaced) > 0
                ? new CallChange(CallChangeKind.Updated, entry.ToDto())
                : null;
        }

        entry.Participants.Add(participant);
        return new CallChange(CallChangeKind.ParticipantJoined, entry.ToDto(), participant.UserId);
    }

    private CallChange? LeaveLocked(Guid conversationId, CallParticipant participant)
    {
        if (!_calls.TryGetValue(conversationId, out var entry) || !entry.Participants.Remove(participant))
        {
            return null;
        }

        entry.Screens.RemoveAll(s => s.Participant == participant);
        return entry.Participants.Count == 0
            ? EndLocked(conversationId)
            : new CallChange(CallChangeKind.ParticipantLeft, entry.ToDto(), participant.UserId);
    }

    /// <summary>
    /// Keeps the order of screens that are still shared and adds new ones after them.
    /// </summary>
    private static CallChange? SetScreensLocked(Entry entry, IReadOnlyList<ScreenShare> actual)
    {
        var current = actual.Where(s => entry.Participants.Contains(s.Participant)).ToList();
        var before = entry.Screens.ToList();
        entry.Screens.RemoveAll(s => !current.Contains(s));
        entry.Screens.AddRange(current.Except(entry.Screens));
        return entry.Screens.SequenceEqual(before) ? null : new CallChange(CallChangeKind.Updated, entry.ToDto());
    }

    private CallChange? EndLocked(Guid conversationId) =>
        _calls.Remove(conversationId, out var entry) ? new CallChange(CallChangeKind.Ended, entry.ToDto()) : null;

    private sealed record Entry(Guid Id, Guid ConversationId, Guid StartedBy, DateTimeOffset StartedAt)
    {
        public List<CallParticipant> Participants { get; } = [];

        public List<ScreenShare> Screens { get; } = [];

        public CallDto ToDto() => new(
            Id,
            ConversationId,
            StartedBy,
            StartedAt,
            [.. Participants.Select(p => p.UserId)],
            [.. Screens.Select(s => s.Participant.UserId)]);
    }
}
