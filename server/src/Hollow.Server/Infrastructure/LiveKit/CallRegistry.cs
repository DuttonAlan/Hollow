using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;

namespace Hollow.Server.Infrastructure.LiveKit;

public enum CallChangeKind
{
    Started,
    ParticipantJoined,
    ParticipantLeft,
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

public sealed record CallSnapshot(DateTimeOffset StartedAt, IReadOnlyList<CallParticipant> Participants);

/// <summary>
/// The running calls, one per conversation at most. Kept in memory only: LiveKit's rooms are the source of truth.
/// A call starts when the first participant joins and ends when the last one leaves.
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

                if (_calls.TryGetValue(conversationId, out var entry))
                {
                    foreach (var gone in entry.Participants.Except(snapshot.Participants).ToList())
                    {
                        changes.Add(LeaveLocked(conversationId, gone));
                    }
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
            entry.Participants[i] = participant;
            return null;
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

        return entry.Participants.Count == 0
            ? EndLocked(conversationId)
            : new CallChange(CallChangeKind.ParticipantLeft, entry.ToDto(), participant.UserId);
    }

    private CallChange? EndLocked(Guid conversationId) =>
        _calls.Remove(conversationId, out var entry) ? new CallChange(CallChangeKind.Ended, entry.ToDto()) : null;

    private sealed record Entry(Guid Id, Guid ConversationId, Guid StartedBy, DateTimeOffset StartedAt)
    {
        public List<CallParticipant> Participants { get; } = [];

        public CallDto ToDto() => new(Id, ConversationId, StartedBy, StartedAt, [.. Participants.Select(p => p.UserId)]);
    }
}
