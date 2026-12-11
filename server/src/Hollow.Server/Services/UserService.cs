using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

public sealed class UserService(HollowDbContext db, ConnectionRegistry gateway)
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

    /// <summary>
    /// Pins or unpins another user for the caller. Pinning twice or unpinning someone who isn't pinned changes
    /// nothing. The caller's other devices hear about a change.
    /// </summary>
    public async Task SetPinnedAsync(Guid userId, Guid otherId, bool pinned, CancellationToken ct)
    {
        if (otherId == userId)
        {
            throw new ValidationException("userId", "You can't pin yourself.");
        }

        if (!await db.Users.AnyAsync(u => u.Id == otherId, ct))
        {
            throw new NotFoundException();
        }

        bool changed;
        if (pinned)
        {
            changed = !await db.PinnedUsers.AnyAsync(p => p.UserId == userId && p.PinnedUserId == otherId, ct);
            if (changed)
            {
                db.PinnedUsers.Add(new PinnedUser { UserId = userId, PinnedUserId = otherId });
                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException ex) when (ex.IsUniqueViolation())
                {
                    // Pinned on another device at the same moment, which sends the event.
                    changed = false;
                }
            }
        }
        else
        {
            changed = await db.PinnedUsers
                .Where(p => p.UserId == userId && p.PinnedUserId == otherId)
                .ExecuteDeleteAsync(ct) > 0;
        }

        if (changed)
        {
            await gateway.SendToUserAsync(
                userId, GatewayEnvelope.Create(GatewayEvents.PinUpdated, new PinData(otherId, pinned)), CancellationToken.None);
        }
    }
}
