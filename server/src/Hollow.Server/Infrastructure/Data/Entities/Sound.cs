namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// A short sound of the server's soundboard, which anyone in a call can play to everyone in it. Its audio never
/// changes.
/// </summary>
public class Sound
{
    public Guid Id { get; init; } = Ids.New();

    public required string Name { get; init; }

    /// <summary>
    /// One emoji shown on its button, or null.
    /// </summary>
    public string? Emoji { get; init; }

    public int DurationMs { get; init; }

    /// <summary>
    /// Null once the user who added it is gone.
    /// </summary>
    public Guid? CreatedById { get; init; }
    public User? CreatedBy { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
