namespace Hollow.Server.Infrastructure.Data.Entities;

public enum ConversationKind
{
    Direct = 0,
    Group = 1,
}

public class Conversation
{
    public Guid Id { get; init; } = Ids.New();

    public ConversationKind Kind { get; init; }

    /// <summary>
    /// Only set for groups; direct conversations are named after the other member.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The member who manages the group. Only set for groups; always one of the members.
    /// </summary>
    public Guid? OwnerId { get; set; }
    public User? Owner { get; init; }

    /// <summary>
    /// The group's picture, or null for none. Only set for groups; every new picture gets a new ID.
    /// </summary>
    public Guid? AvatarId { get; set; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Time of the latest message, or of creation if there is none. Conversation lists sort by it.
    /// </summary>
    public DateTimeOffset LastActivityAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Only set for direct conversations: both member IDs in ascending order, joined by ':'.
    /// Unique, so two users share at most one direct conversation.
    /// </summary>
    public string? DirectKey { get; init; }

    public ICollection<ConversationMember> Members { get; } = [];

    public ICollection<Message> Messages { get; } = [];
}
