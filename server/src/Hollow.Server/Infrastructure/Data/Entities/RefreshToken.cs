namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// A refresh token. Each one works once: refreshing revokes it and issues a successor in the same family.
/// Presenting a revoked token again revokes the whole family, which logs out a stolen copy and the original alike.
/// The exception is a retry shortly after, while the successor is unused: that successor is replaced.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; init; } = Ids.New();

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    /// <summary>
    /// All tokens descended from one login share a family.
    /// </summary>
    public Guid FamilyId { get; init; }

    /// <summary>
    /// The token this one was issued for, or null for the first of a family. Not a foreign key.
    /// </summary>
    public Guid? PreviousId { get; init; }

    /// <summary>
    /// SHA-256 of the token. The token itself is only ever known to the client.
    /// </summary>
    public required byte[] TokenHash { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? RevokedAt { get; set; }
}
