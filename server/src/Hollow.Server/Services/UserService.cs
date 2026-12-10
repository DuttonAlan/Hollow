using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

public sealed class UserService(HollowDbContext db)
{
    public async Task<CurrentUserDto> GetCurrentAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException();
        return CurrentUserDto.From(user);
    }

    public Task<bool> IsAdminAsync(Guid userId, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Id == userId && u.IsAdmin, ct);

    /// <summary>
    /// Users whose username contains <paramref name="search"/>, prefix matches first. Never includes the caller.
    /// </summary>
    public async Task<List<UserDto>> SearchAsync(Guid userId, string? search, int? limit, CancellationToken ct)
    {
        var query = AccountRules.NormalizeUsername(search);
        if (query.Length == 0)
        {
            return [];
        }

        return await db.Users.AsNoTracking()
            .Where(u => u.Id != userId && u.Username.Contains(query))
            .OrderBy(u => u.Username.StartsWith(query) ? 0 : 1)
            .ThenBy(u => u.Username)
            .Take(Math.Clamp(limit ?? 20, 1, 50))
            .Select(u => new UserDto(u.Id, u.Username, u.DisplayName))
            .ToListAsync(ct);
    }
}
