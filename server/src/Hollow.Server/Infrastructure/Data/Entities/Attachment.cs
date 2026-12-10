namespace Hollow.Server.Infrastructure.Data.Entities;

public class Attachment
{
    public Guid Id { get; init; } = Ids.New();

    /// <summary>
    /// Who uploaded the file. Only they can send it, and only they can open it until then.
    /// </summary>
    public Guid UploaderId { get; init; }
    public User Uploader { get; init; } = null!;

    /// <summary>
    /// The message the file was sent with, or null if it wasn't sent yet or the message was deleted.
    /// </summary>
    public Guid? MessageId { get; init; }
    public Message? Message { get; init; }

    /// <summary>
    /// Place among the message's attachments, starting at 0.
    /// </summary>
    public int Position { get; init; }

    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public long SizeBytes { get; init; }

    /// <summary>
    /// Dimensions in pixels as the image is shown. Only set for images that have a thumbnail.
    /// </summary>
    public int? Width { get; init; }

    /// <inheritdoc cref="Width"/>
    public int? Height { get; init; }

    /// <summary>
    /// Key in the file storage backend; never exposed to clients directly.
    /// </summary>
    public required string StorageKey { get; init; }

    public string ThumbnailKey => StorageKey + ".thumbnail";

    public bool IsImage => Width is not null;

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
