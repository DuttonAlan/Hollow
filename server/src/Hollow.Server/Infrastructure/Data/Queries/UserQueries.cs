using Hollow.Server.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Infrastructure.Data.Queries;

public static class UserQueries
{
    /// <summary>
    /// Everyone on the server, by display name.
    /// </summary>
    public static Task<List<UserDto>> ListUsersAsync(this HollowDbContext db, CancellationToken ct) =>
        db.Users.AsNoTracking()
            .OrderBy(u => u.DisplayName)
            .ThenBy(u => u.Username)
            .Select(u => new UserDto(u.Id, u.Username, u.DisplayName))
            .ToListAsync(ct);

    /// <summary>
    /// The users the user pinned, in the order they were pinned.
    /// </summary>
    public static Task<List<Guid>> PinnedUserIdsAsync(this HollowDbContext db, Guid userId, CancellationToken ct) =>
        db.PinnedUsers.AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderBy(p => p.CreatedAt)
            .Select(p => p.PinnedUserId)
            .ToListAsync(ct);
}
