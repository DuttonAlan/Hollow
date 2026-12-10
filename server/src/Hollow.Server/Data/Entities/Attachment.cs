namespace Hollow.Server.Data.Entities;

public class Attachment
{
    public Guid Id { get; init; } = Ids.New();

    public Guid MessageId { get; init; }
    public Message Message { get; init; } = null!;

    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public long SizeBytes { get; init; }

    /// <summary>
    /// Key in the file storage backend; never exposed to clients directly.
    /// </summary>
    public required string StorageKey { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
