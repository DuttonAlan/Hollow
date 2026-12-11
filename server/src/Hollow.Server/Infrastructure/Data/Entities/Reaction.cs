namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// An emoji a user put on a message. A user can put several different emoji on the same message, each once.
/// </summary>
public class Reaction
{
    public Guid MessageId { get; init; }
    public Message Message { get; init; } = null!;

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public required string Emoji { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
