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
}
