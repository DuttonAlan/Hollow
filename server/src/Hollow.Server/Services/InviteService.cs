using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Creates, lists and deletes unused invites.
/// </summary>
public sealed class InviteService(HollowDbContext db)
{
    public const int DefaultExpiryHours = 7 * 24;
    public const int MaxExpiryHours = 30 * 24;

    public Task<List<InviteDto>> ListAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        return db.Invites.AsNoTracking()
            .Where(i => i.UsedAt == null && (i.ExpiresAt == null || i.ExpiresAt > now))
            .OrderByDescending(i => i.Id)
            .Select(i => new InviteDto(i.Id, i.Code, i.CreatedAt, i.ExpiresAt))
            .ToListAsync(ct);
    }

    public async Task<InviteDto> CreateAsync(Guid userId, CreateInviteRequest request, CancellationToken ct)
    {
        var hours = request.ExpiresInHours ?? DefaultExpiryHours;
        if (hours is < 1 or > MaxExpiryHours)
        {
            throw new ValidationException("expiresInHours", $"Use 1–{MaxExpiryHours} hours.");
        }

        var now = DateTimeOffset.UtcNow;
        var invite = new Invite
        {
            Code = InviteCodes.New(),
            CreatedByUserId = userId,
            CreatedAt = now,
            ExpiresAt = now.AddHours(hours),
        };
        db.Invites.Add(invite);
        await db.SaveChangesAsync(ct);

        return new InviteDto(invite.Id, invite.Code, invite.CreatedAt, invite.ExpiresAt);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var deleted = await db.Invites.Where(i => i.Id == id && i.UsedAt == null).ExecuteDeleteAsync(ct);
        if (deleted == 0)
        {
            throw new NotFoundException();
        }
    }
}
