namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// An emoji of the server's own, written as <c>:name:</c> in messages and reactions. Its picture never changes.
/// </summary>
public class CustomEmoji
{
    public Guid Id { get; init; } = Ids.New();

    /// <summary>
    /// Unique, lower-case letters, digits and underscores.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The picture is a GIF with several frames, kept as it was uploaded. Otherwise it is a WebP.
    /// </summary>
    public bool IsAnimated { get; init; }

    /// <summary>
    /// Null once the user who added it is gone.
    /// </summary>
    public Guid? CreatedById { get; init; }
    public User? CreatedBy { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
