namespace Hollow.Server.Data.Entities;

public class ConversationMember
{
    public Guid ConversationId { get; init; }
    public Conversation Conversation { get; init; } = null!;

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public DateTimeOffset JoinedAt { get; init; } = DateTimeOffset.UtcNow;
}
