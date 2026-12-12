namespace Hollow.Server.Infrastructure.Data.Entities;

public class Message
{
    /// <summary>
    /// UUIDv7, so messages in a conversation are ordered by ID.
    /// </summary>
    public Guid Id { get; init; } = Ids.New();

    public Guid ConversationId { get; init; }
    public Conversation Conversation { get; init; } = null!;

    public Guid AuthorId { get; init; }
    public User Author { get; init; } = null!;

    public required string Content { get; set; }

    /// <summary>
    /// The message this one answers, in the same conversation. Null if it answers none or that message was deleted.
    /// </summary>
    public Guid? ReplyToId { get; init; }
    public Message? ReplyTo { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Time of the latest edit, or null if the message was never edited.
    /// </summary>
    public DateTimeOffset? EditedAt { get; set; }

    /// <summary>
    /// When a member pinned the message to the conversation, or null if it isn't pinned.
    /// </summary>
    public DateTimeOffset? PinnedAt { get; set; }

    /// <summary>
    /// Who pinned the message. Set exactly when <see cref="PinnedAt"/> is.
    /// </summary>
    public Guid? PinnedById { get; set; }
    public User? PinnedBy { get; init; }

    public ICollection<Attachment> Attachments { get; } = [];

    public ICollection<Reaction> Reactions { get; } = [];
}
