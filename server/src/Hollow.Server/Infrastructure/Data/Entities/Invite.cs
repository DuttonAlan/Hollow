namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// Single-use invite code required to register an account.
/// </summary>
public class Invite
{
    public Guid Id { get; init; } = Ids.New();

    public required string Code { get; init; }

    /// <summary>
    /// Null for invites created by the server itself (the bootstrap invite).
    /// </summary>
    public Guid? CreatedByUserId { get; init; }
    public User? CreatedByUser { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>
    /// The account registered with this invite becomes an admin. Set on the bootstrap invite.
    /// </summary>
    public bool GrantsAdmin { get; init; }

    public Guid? UsedByUserId { get; set; }
    public User? UsedByUser { get; set; }

    public DateTimeOffset? UsedAt { get; set; }
}
