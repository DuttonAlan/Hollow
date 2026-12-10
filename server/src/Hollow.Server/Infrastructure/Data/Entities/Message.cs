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

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Time of the latest edit, or null if the message was never edited.
    /// </summary>
    public DateTimeOffset? EditedAt { get; set; }

    public ICollection<Attachment> Attachments { get; } = [];
}
