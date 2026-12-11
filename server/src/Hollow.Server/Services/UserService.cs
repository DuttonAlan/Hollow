using System.Globalization;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Profiles, statuses and pins. Everyone hears about a change to a profile or status, the user's own devices too.
/// </summary>
public sealed class UserService(HollowDbContext db, ConnectionRegistry gateway, AvatarService avatars)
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
            .Select(UserDto.Projection)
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

    public async Task<CurrentUserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct)
    {
        var displayName = (request.DisplayName ?? "").Trim();
        if (AccountRules.DisplayNameError(displayName) is { } error)
        {
            throw new ValidationException("displayName", error);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException();
        user.DisplayName = displayName;
        await db.SaveChangesAsync(ct);
        await AnnounceAsync(user);
        return CurrentUserDto.From(user);
    }

    /// <summary>
    /// Chooses the color behind the initial.
    /// </summary>
    public async Task<CurrentUserDto> SetAvatarColorAsync(Guid userId, SetAvatarColorRequest request, CancellationToken ct)
    {
        if (request.Color is not (>= 1 and <= AccountRules.AvatarColors))
        {
            throw new ValidationException("color", $"Use a color from 1 to {AccountRules.AvatarColors}.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException();
        if (user.AvatarColor != request.Color)
        {
            user.AvatarColor = request.Color.Value;
            await db.SaveChangesAsync(ct);
            await AnnounceAsync(user);
        }

        return CurrentUserDto.From(user);
    }

    /// <summary>
    /// Sets the availability and replaces the custom status.
    /// </summary>
    public async Task<CurrentUserDto> SetStatusAsync(Guid userId, SetStatusRequest request, CancellationToken ct)
    {
        var availability = request.Availability ?? Availability.Online;
        var emoji = NullIfEmpty(request.Emoji);
        var text = NullIfEmpty(request.Text);
        var expiresAt = emoji is null && text is null ? null : request.ExpiresAt;

        var errors = new Dictionary<string, string[]>();
        if (!Enum.IsDefined(availability))
        {
            errors["availability"] = ["Use online, away or doNotDisturb."];
        }

        if (emoji is not null && (emoji.Length > AccountRules.StatusEmojiMaxLength || new StringInfo(emoji).LengthInTextElements != 1))
        {
            errors["emoji"] = ["Use one emoji."];
        }

        if (text?.Length > AccountRules.StatusTextMaxLength)
        {
            errors["text"] = [$"Use at most {AccountRules.StatusTextMaxLength} characters."];
        }

        if (expiresAt <= DateTimeOffset.UtcNow)
        {
            errors["expiresAt"] = ["Pick a time in the future."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException();
        user.Availability = availability;
        user.StatusEmoji = emoji;
        user.StatusText = text;
        user.StatusExpiresAt = expiresAt;
        await db.SaveChangesAsync(ct);
        await AnnounceAsync(user);
        return CurrentUserDto.From(user);
    }

    /// <summary>
    /// Replaces the user's picture with one made from the upload.
    /// </summary>
    public async Task<CurrentUserDto> SetAvatarAsync(Guid userId, Stream upload, AvatarCrop crop, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId, ct))
        {
            throw new NotFoundException();
        }

        var avatarId = await avatars.StoreAsync(upload, crop, ct);
        try
        {
            return await ReplaceAvatarAsync(userId, avatarId, ct);
        }
        catch
        {
            await avatars.DeleteAsync(avatarId);
            throw;
        }
    }

    public Task<CurrentUserDto> RemoveAvatarAsync(Guid userId, CancellationToken ct) => ReplaceAvatarAsync(userId, null, ct);

    /// <summary>
    /// Removes custom statuses whose time is up and tells everyone. Clients never see them once expired, but
    /// still show them until they hear about it.
    /// </summary>
    public async Task ClearExpiredStatusesAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var userIds = await db.Users.Where(u => u.StatusExpiresAt <= now).Select(u => u.Id).ToListAsync(ct);
        foreach (var userId in userIds)
        {
            // The user may have set a new status in the meantime.
            var cleared = await db.Users
                .Where(u => u.Id == userId && u.StatusExpiresAt <= now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.StatusEmoji, (string?)null)
                    .SetProperty(u => u.StatusText, (string?)null)
                    .SetProperty(u => u.StatusExpiresAt, (DateTimeOffset?)null), ct);
            if (cleared > 0 && await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct) is { } user)
            {
                await AnnounceAsync(user);
            }
        }
    }

    private async Task<CurrentUserDto> ReplaceAvatarAsync(Guid userId, Guid? avatarId, CancellationToken ct)
    {
        User user;
        Guid? previous;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            user = await db.LockUserAsync(userId, ct) ?? throw new NotFoundException();
            previous = user.AvatarId;
            user.AvatarId = avatarId;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        await avatars.DeleteAsync(previous);
        if (previous != avatarId)
        {
            await AnnounceAsync(user);
        }

        return CurrentUserDto.From(user);
    }

    /// <summary>
    /// Not cancellable: the change is saved, so everyone must hear about it even if the caller hung up.
    /// </summary>
    private Task AnnounceAsync(User user) =>
        gateway.SendToEveryoneAsync(GatewayEnvelope.Create(GatewayEvents.UserUpdated, UserDto.From(user)), CancellationToken.None);

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
