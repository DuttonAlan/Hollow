using Hollow.Server.Attachments;
using Hollow.Server.Auth;
using Hollow.Server.Data;
using Hollow.Server.Data.Entities;
using Hollow.Server.Gateway;
using Hollow.Server.Users;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Conversations;

public sealed record CreateGroupRequest(string? Name, IReadOnlyList<Guid>? MemberIds);

public sealed record RenameGroupRequest(string? Name);

public sealed record AddMembersRequest(IReadOnlyList<Guid>? MemberIds);

/// <summary>
/// Creating groups and managing their name and members. Direct conversations have no owner and fixed members,
/// so every change to one answers 403.
/// </summary>
public static class GroupEndpoints
{
    public const int MaxNameLength = 100;
    public const int MaxMembers = 100;

    public static IEndpointRouteBuilder MapGroupEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/conversations").RequireAuthorization();
        group.MapPost("/group", CreateAsync);
        group.MapPatch("/{id:guid}", RenameAsync);
        group.MapPost("/{id:guid}/members", AddMembersAsync);
        group.MapDelete("/{id:guid}/members/{memberId:guid}", RemoveMemberAsync);
        return app;
    }

    private static async Task<Results<Created<ConversationDto>, ValidationProblem>> CreateAsync(
        CreateGroupRequest request, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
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
        else if (await MembersErrorAsync(db, others, existingCount: 1, ct) is { } membersError)
        {
            errors["memberIds"] = [membersError];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var conversation = new Conversation { Kind = ConversationKind.Group, Name = name, OwnerId = userId };
        foreach (var memberId in others.Prepend(userId))
        {
            conversation.Members.Add(new ConversationMember { ConversationId = conversation.Id, UserId = memberId });
        }

        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct);

        await gateway.SendConversationAsync(db, GatewayEvents.ConversationCreated, conversation.Id, [userId, .. others]);
        var dto = (await db.FindForUserAsync(conversation.Id, userId, ct))!;
        return TypedResults.Created($"/conversations/{dto.Id}", dto);
    }

    private static async Task<Results<Ok<ConversationDto>, NotFound, ProblemHttpResult, ValidationProblem>> RenameAsync(
        Guid id, RenameGroupRequest request, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            return TypedResults.NotFound();
        }

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(id, ct);
            if (conversation?.OwnerId != userId)
            {
                return OwnerOnly();
            }

            var name = (request.Name ?? "").Trim();
            if (NameError(name) is { } error)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = [error] });
            }

            conversation.Name = name;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        await gateway.SendConversationAsync(
            db, GatewayEvents.ConversationUpdated, id, await db.MemberIdsAsync(id, CancellationToken.None));
        return await db.FindForUserAsync(id, userId, ct) is { } dto ? TypedResults.Ok(dto) : TypedResults.NotFound();
    }

    /// <summary>
    /// Adds users to the group; ones who are members already are ignored. New members see the whole history,
    /// and all of it counts as read.
    /// </summary>
    private static async Task<Results<Ok<ConversationDto>, NotFound, ProblemHttpResult, ValidationProblem>> AddMembersAsync(
        Guid id, AddMembersRequest request, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            return TypedResults.NotFound();
        }

        List<Guid> existing;
        List<Guid> added;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(id, ct);
            if (conversation?.OwnerId != userId)
            {
                return OwnerOnly();
            }

            existing = await db.MemberIdsAsync(id, ct);
            added = (request.MemberIds ?? []).Except(existing).ToList();
            if (added.Count > 0 && await MembersErrorAsync(db, added, existing.Count, ct) is { } error)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["memberIds"] = [error] });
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
        return await db.FindForUserAsync(id, userId, ct) is { } dto ? TypedResults.Ok(dto) : TypedResults.NotFound();
    }

    /// <summary>
    /// Removes a member (owner only) or, with the caller's own ID, leaves the group. If the owner leaves, the
    /// longest-standing member becomes the owner. If nobody is left, the group, its messages and their files
    /// are deleted.
    /// </summary>
    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> RemoveMemberAsync(
        Guid id,
        Guid memberId,
        HttpContext http,
        HollowDbContext db,
        ConnectionRegistry gateway,
        AttachmentCleaner cleaner,
        CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        List<Guid> remaining;
        bool ownerChanged;
        List<Guid> orphanedAttachments = [];
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(id, ct);
            if (conversation is null || !await db.IsMemberAsync(id, userId, ct))
            {
                return TypedResults.NotFound();
            }

            if (conversation.Kind != ConversationKind.Group)
            {
                return TypedResults.Problem("You can't leave a direct conversation.", statusCode: StatusCodes.Status403Forbidden);
            }

            if (memberId != userId && conversation.OwnerId != userId)
            {
                return OwnerOnly();
            }

            var removed = await db.ConversationMembers
                .Where(m => m.ConversationId == id && m.UserId == memberId)
                .ExecuteDeleteAsync(ct);
            if (removed == 0)
            {
                return TypedResults.NotFound();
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

        await cleaner.DeleteAsync(orphanedAttachments);
        return TypedResults.NoContent();
    }

    private static string? NameError(string name) =>
        name.Length is 0 or > MaxNameLength ? $"Use 1–{MaxNameLength} characters." : null;

    private static async Task<string?> MembersErrorAsync(
        HollowDbContext db, List<Guid> newMemberIds, int existingCount, CancellationToken ct)
    {
        if (existingCount + newMemberIds.Count > MaxMembers)
        {
            return $"A group can have at most {MaxMembers} members.";
        }

        var known = await db.Users.CountAsync(u => newMemberIds.Contains(u.Id), ct);
        return known < newMemberIds.Count ? "Some of these users don't exist." : null;
    }

    private static ProblemHttpResult OwnerOnly() =>
        TypedResults.Problem("Only the group's owner can do this.", statusCode: StatusCodes.Status403Forbidden);
}
