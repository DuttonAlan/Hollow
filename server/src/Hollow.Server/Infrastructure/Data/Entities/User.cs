namespace Hollow.Server.Infrastructure.Data.Entities;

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

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public ICollection<ConversationMember> Memberships { get; } = [];
}
