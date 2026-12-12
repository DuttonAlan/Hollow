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
    /// Who wrote the messages, wrote the messages they answer or pinned them, including users who are no longer
    /// members.
    /// </summary>
    public static Task<List<UserDto>> UsersOfMessagesAsync(
        this HollowDbContext db, IEnumerable<MessageDto> messages, CancellationToken ct)
    {
        var ids = messages
            .SelectMany(m => new[] { m.AuthorId, m.ReplyTo?.AuthorId, m.Pin?.UserId })
            .OfType<Guid>()
            .Distinct()
            .ToList();
        return db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(UserDto.Projection)
            .ToListAsync(ct);
    }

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
    /// The avatar color from 1 to <paramref name="colors"/> that the fewest users have, the lowest of them on a tie,
    /// so that everyone looks different for as long as there are enough colors.
    /// </summary>
    public static async Task<int> LeastUsedAvatarColorAsync(this HollowDbContext db, int colors, CancellationToken ct)
    {
        var used = await db.Users.AsNoTracking()
            .GroupBy(u => u.AvatarColor)
            .Select(g => new { Color = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Color, g => g.Count, ct);
        return Enumerable.Range(1, colors).MinBy(c => used.GetValueOrDefault(c));
    }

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
