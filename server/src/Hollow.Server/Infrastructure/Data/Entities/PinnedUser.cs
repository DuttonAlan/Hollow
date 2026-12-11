namespace Hollow.Server.Infrastructure.Data.Entities;

/// <summary>
/// Someone a user pinned, so they come first in that user's list of people. Only the user who pinned sees it.
/// </summary>
public class PinnedUser
{
    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public Guid PinnedUserId { get; init; }
    public User Pinned { get; init; } = null!;

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
