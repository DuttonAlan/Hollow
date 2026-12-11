using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Creating groups and managing their name, picture and members. Direct conversations have no owner and fixed members,
/// so every change to one is forbidden.
/// </summary>
public sealed class GroupService(
    HollowDbContext db, ConnectionRegistry gateway, AttachmentCleaner cleaner, CallService calls, AvatarService avatars)
{
    public const int MaxNameLength = 100;
    public const int MaxMembers = 100;

    public async Task<ConversationDto> CreateAsync(Guid userId, CreateGroupRequest request, CancellationToken ct)
    {
        var name = (request.Name ?? "").Trim();
        var others = (request.MemberIds ?? []).Where(id => id != userId).Distinct().ToList();

        var errors = new Dictionary<string, string[]>();
        if (NameError(name) is { } nameError)
        {
            errors["name"] = [nameError];
        }

        if (others.Count == 0)
        {
            errors["memberIds"] = ["Add at least one other member."];
        }
        else if (await MembersErrorAsync(others, existingCount: 1, ct) is { } membersError)
        {
            errors["memberIds"] = [membersError];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        var conversation = new Conversation { Kind = ConversationKind.Group, Name = name, OwnerId = userId };
        foreach (var memberId in others.Prepend(userId))
        {
            conversation.Members.Add(new ConversationMember { ConversationId = conversation.Id, UserId = memberId });
        }

        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct);

        await gateway.SendConversationAsync(db, GatewayEvents.ConversationCreated, conversation.Id, [userId, .. others]);
        return (await db.FindForUserAsync(conversation.Id, userId, ct))!;
    }

    public async Task<ConversationDto> RenameAsync(Guid id, Guid userId, RenameGroupRequest request, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            throw new NotFoundException();
        }

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(id, ct);
            if (conversation?.OwnerId != userId)
            {
                throw OwnerOnly();
            }

            var name = (request.Name ?? "").Trim();
            if (NameError(name) is { } error)
            {
                throw new ValidationException("name", error);
            }

            conversation.Name = name;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        await gateway.SendConversationAsync(
            db, GatewayEvents.ConversationUpdated, id, await db.MemberIdsAsync(id, CancellationToken.None));
        return await db.FindForUserAsync(id, userId, ct) ?? throw new NotFoundException();
    }

    /// <summary>
    /// Replaces the group's picture with one made from the upload. Owner only.
    /// </summary>
    public async Task<ConversationDto> SetAvatarAsync(Guid id, Guid userId, Stream upload, AvatarCrop crop, CancellationToken ct)
    {
        // Checked before the work of making the picture, and again when it is saved.
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            throw new NotFoundException();
        }

        if (!await db.Conversations.AnyAsync(c => c.Id == id && c.OwnerId == userId, ct))
        {
            throw OwnerOnly();
        }

        var avatarId = await avatars.StoreAsync(upload, crop, ct);
        try
        {
            return await ReplaceAvatarAsync(id, userId, avatarId, ct);
        }
        catch
        {
            await avatars.DeleteAsync(avatarId);
            throw;
        }
    }

    /// <summary>
    /// Owner only.
    /// </summary>
    public Task<ConversationDto> RemoveAvatarAsync(Guid id, Guid userId, CancellationToken ct) =>
        ReplaceAvatarAsync(id, userId, null, ct);

    private async Task<ConversationDto> ReplaceAvatarAsync(Guid id, Guid userId, Guid? avatarId, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            throw new NotFoundException();
        }

        Guid? previous;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(id, ct);
            if (conversation?.OwnerId != userId)
            {
                throw OwnerOnly();
            }

            previous = conversation.AvatarId;
            conversation.AvatarId = avatarId;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        await avatars.DeleteAsync(previous);
        if (previous != avatarId)
        {
            await gateway.SendConversationAsync(
                db, GatewayEvents.ConversationUpdated, id, await db.MemberIdsAsync(id, CancellationToken.None));
        }

        return await db.FindForUserAsync(id, userId, ct) ?? throw new NotFoundException();
    }

    /// <summary>
    /// Adds users to the group; ones who are members already are ignored. New members see the whole history,
    /// and all of it counts as read.
    /// </summary>
    public async Task<ConversationDto> AddMembersAsync(Guid id, Guid userId, AddMembersRequest request, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            throw new NotFoundException();
        }

        List<Guid> existing;
        List<Guid> added;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(id, ct);
            if (conversation?.OwnerId != userId)
            {
                throw OwnerOnly();
            }

            existing = await db.MemberIdsAsync(id, ct);
            added = (request.MemberIds ?? []).Except(existing).ToList();
            if (added.Count > 0 && await MembersErrorAsync(added, existing.Count, ct) is { } error)
            {
                throw new ValidationException("memberIds", error);
            }

            var newestMessageId = await db.NewestMessageIdAsync(id, ct);
            db.ConversationMembers.AddRange(added.Select(memberId => new ConversationMember
            {
                ConversationId = id,
                UserId = memberId,
                LastReadMessageId = newestMessageId,
            }));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        var users = await db.Users.AsNoTracking().Where(u => added.Contains(u.Id)).ToListAsync(CancellationToken.None);
        foreach (var user in users)
        {
            await gateway.SendToUsersAsync(
                existing,
                GatewayEnvelope.Create(GatewayEvents.MemberAdded, new MemberAddedData(id, UserDto.From(user))),
                CancellationToken.None);
        }

        await gateway.SendConversationAsync(db, GatewayEvents.ConversationCreated, id, added);
        await calls.AnnounceToAsync(id, added);
        return await db.FindForUserAsync(id, userId, ct) ?? throw new NotFoundException();
    }

    /// <summary>
    /// Removes a member (owner only) or, with the caller's own ID, leaves the group. If the owner leaves, the
    /// longest-standing member becomes the owner. If nobody is left, the group, its messages, its picture and the
    /// files are deleted.
    /// </summary>
    public async Task RemoveMemberAsync(Guid id, Guid memberId, Guid userId, CancellationToken ct)
    {
        List<Guid> remaining;
        bool ownerChanged;
        List<Guid> orphanedAttachments = [];
        Guid? orphanedAvatar = null;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(id, ct);
            if (conversation is null || !await db.IsMemberAsync(id, userId, ct))
            {
                throw new NotFoundException();
            }

            if (conversation.Kind != ConversationKind.Group)
            {
                throw new ForbiddenException("You can't leave a direct conversation.");
            }

            if (memberId != userId && conversation.OwnerId != userId)
            {
                throw OwnerOnly();
            }

            var removed = await db.ConversationMembers
                .Where(m => m.ConversationId == id && m.UserId == memberId)
                .ExecuteDeleteAsync(ct);
            if (removed == 0)
            {
                throw new NotFoundException();
            }

            remaining = await db.ConversationMembers
                .Where(m => m.ConversationId == id)
                .OrderBy(m => m.JoinedAt)
                .ThenBy(m => m.UserId)
                .Select(m => m.UserId)
                .ToListAsync(ct);

            ownerChanged = conversation.OwnerId == memberId && remaining.Count > 0;
            if (ownerChanged)
            {
                conversation.OwnerId = remaining[0];
            }
            else if (remaining.Count == 0)
            {
                orphanedAttachments = await db.Attachments
                    .Where(a => a.Message!.ConversationId == id)
                    .Select(a => a.Id)
                    .ToListAsync(ct);
                orphanedAvatar = conversation.AvatarId;
                db.Conversations.Remove(conversation);
            }

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        await gateway.SendToUsersAsync(
            [.. remaining, memberId],
            GatewayEnvelope.Create(GatewayEvents.MemberRemoved, new MemberRemovedData(id, memberId)),
            CancellationToken.None);
        if (ownerChanged)
        {
            await gateway.SendConversationAsync(db, GatewayEvents.ConversationUpdated, id, remaining);
        }

        await calls.RemoveFormerMemberAsync(id, memberId);
        await cleaner.DeleteAsync(orphanedAttachments);
        await avatars.DeleteAsync(orphanedAvatar);
    }

    private static string? NameError(string name) =>
        name.Length is 0 or > MaxNameLength ? $"Use 1–{MaxNameLength} characters." : null;

    private async Task<string?> MembersErrorAsync(List<Guid> newMemberIds, int existingCount, CancellationToken ct)
    {
        if (existingCount + newMemberIds.Count > MaxMembers)
        {
            return $"A group can have at most {MaxMembers} members.";
        }

        var known = await db.Users.CountAsync(u => newMemberIds.Contains(u.Id), ct);
        return known < newMemberIds.Count ? "Some of these users don't exist." : null;
    }

    private static ForbiddenException OwnerOnly() => new("Only the group's owner can do this.");
}
