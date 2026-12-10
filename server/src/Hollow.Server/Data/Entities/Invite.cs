namespace Hollow.Server.Data.Entities;

/// <summary>Single-use invite code required to register an account.</summary>
public class Invite
{
    public Guid Id { get; init; } = Ids.New();

    public required string Code { get; init; }

    /// <summary>Null for invites created by the server admin (e.g. the bootstrap invite).</summary>
    public Guid? CreatedByUserId { get; init; }
    public User? CreatedByUser { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ExpiresAt { get; init; }

    public Guid? UsedByUserId { get; set; }
    public User? UsedByUser { get; set; }

    public DateTimeOffset? UsedAt { get; set; }
}
