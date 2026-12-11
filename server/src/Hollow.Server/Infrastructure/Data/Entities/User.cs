namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// What a user tells others about whether to reach them. Only shown while they are online.
/// </summary>
public enum Availability
{
    Online = 0,
    Away = 1,

    /// <summary>
    /// Their clients show no notifications and don't ring.
    /// </summary>
    DoNotDisturb = 2,
}

public class User
{
    public Guid Id { get; init; } = Ids.New();

    /// <summary>
    /// Unique login name, stored lower-case.
    /// </summary>
    public required string Username { get; set; }

    public required string DisplayName { get; set; }

    public required string PasswordHash { get; set; }

    /// <summary>
    /// Admins can create invites.
    /// </summary>
    public bool IsAdmin { get; set; }

    /// <summary>
    /// The profile picture, or null for none. Every new picture gets a new ID, so a picture never changes.
    /// </summary>
    public Guid? AvatarId { get; set; }

    /// <summary>
    /// The color behind the initial while there is no picture, from 1 to <see cref="Services.AccountRules.AvatarColors"/>.
    /// New users get the one fewest others have, and can choose another.
    /// </summary>
    public int AvatarColor { get; set; } = 1;

    public Availability Availability { get; set; }

    /// <summary>
    /// One emoji of the custom status. A custom status has an emoji, a text or both.
    /// </summary>
    public string? StatusEmoji { get; set; }

    public string? StatusText { get; set; }

    /// <summary>
    /// When the custom status clears itself, or null to keep it until it is changed.
    /// </summary>
    public DateTimeOffset? StatusExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public ICollection<ConversationMember> Memberships { get; } = [];
}
