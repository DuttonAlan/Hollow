namespace Hollow.Server.Infrastructure.Data.Entities;

public class ConversationMember
{
    public Guid ConversationId { get; init; }
    public Conversation Conversation { get; init; } = null!;

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public DateTimeOffset JoinedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// The newest message this member has read; messages with a greater ID are unread. Null if none were read.
    /// Not a foreign key: the position stays valid when that message is deleted.
    /// </summary>
    public Guid? LastReadMessageId { get; set; }

    /// <summary>
    /// The member doesn't want to be notified of messages and calls. Clients apply it.
    /// </summary>
    public bool IsMuted { get; set; }

    /// <summary>
    /// The member removed it from their conversation list. The next message shows it again.
    /// </summary>
    public bool IsHidden { get; set; }
}
