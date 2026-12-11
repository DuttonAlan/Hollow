using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data.Entities;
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
            .Select(UserDto.Projection)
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

    /// <summary>
    /// Loads the user and locks their row until the transaction ends, so changes to their picture happen one
    /// after another.
    /// </summary>
    public static async Task<User?> LockUserAsync(this HollowDbContext db, Guid userId, CancellationToken ct)
    {
        var rows = await db.Users
            .FromSql($"SELECT * FROM users WHERE id = {userId} FOR UPDATE")
            .ToListAsync(ct);
        return rows.SingleOrDefault();
    }
}
