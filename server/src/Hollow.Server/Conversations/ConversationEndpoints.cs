using Hollow.Server.Api;
using Hollow.Server.Attachments;
using Hollow.Server.Auth;
using Hollow.Server.Data;
using Hollow.Server.Data.Entities;
using Hollow.Server.Gateway;
using Hollow.Server.Users;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Conversations;

public sealed record CreateDirectRequest(Guid UserId);

public sealed record SendMessageRequest(string? Content, string? Nonce, IReadOnlyList<Guid>? AttachmentIds = null);

public sealed record MarkReadRequest(Guid MessageId);

/// <summary>
/// Conversations and their messages. Conversations the caller is not a member of answer 404,
/// so their existence isn't revealed.
/// </summary>
public static class ConversationEndpoints
{
    public const int MaxNonceLength = 64;
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapConversationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/conversations").RequireAuthorization();
        group.MapGet("/", ListAsync);
        group.MapPost("/direct", OpenDirectAsync);
        group.MapGet("/{id:guid}/messages", GetMessagesAsync);
        group.MapPost("/{id:guid}/messages", SendMessageAsync);
        group.MapPost("/{id:guid}/read", MarkReadAsync);
        return app;
    }

    private static async Task<Ok<List<ConversationDto>>> ListAsync(HttpContext http, HollowDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.ListForUserAsync(http.User.GetUserId(), ct));

    /// <summary>
    /// Returns the direct conversation with the user (200), creating it first if there is none (201).
    /// </summary>
    private static async Task<Results<Ok<ConversationDto>, Created<ConversationDto>, NotFound, ValidationProblem>> OpenDirectAsync(
        CreateDirectRequest request, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        if (request.UserId == userId)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["userId"] = ["You can't start a direct conversation with yourself."],
            });
        }

        if (!await db.Users.AnyAsync(u => u.Id == request.UserId, ct))
        {
            return TypedResults.NotFound();
        }

        var key = DirectKey(userId, request.UserId);
        var existing = await db.Conversations.Where(c => c.DirectKey == key).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
        if (existing is { } existingId)
        {
            return TypedResults.Ok((await db.FindForUserAsync(existingId, userId, ct))!);
        }

        var conversation = new Conversation { Kind = ConversationKind.Direct, DirectKey = key };
        conversation.Members.Add(new ConversationMember { ConversationId = conversation.Id, UserId = userId });
        conversation.Members.Add(new ConversationMember { ConversationId = conversation.Id, UserId = request.UserId });
        db.Conversations.Add(conversation);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // The other user opened the same conversation at the same moment.
            db.ChangeTracker.Clear();
            var winner = await db.Conversations.Where(c => c.DirectKey == key).Select(c => c.Id).FirstAsync(ct);
            return TypedResults.Ok((await db.FindForUserAsync(winner, userId, ct))!);
        }

        var dto = (await db.FindForUserAsync(conversation.Id, userId, ct))!;
        await gateway.SendToUsersAsync(
            [userId, request.UserId],
            GatewayEnvelope.Create(GatewayEvents.ConversationCreated, dto),
            CancellationToken.None);

        return TypedResults.Created($"/conversations/{dto.Id}", dto);
    }

    /// <summary>
    /// Messages before the <paramref name="before"/> message ID (or the newest), oldest first.
    /// </summary>
    private static async Task<Results<Ok<MessagePage>, NotFound>> GetMessagesAsync(
        Guid id, Guid? before, int? limit, HttpContext http, HollowDbContext db, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(id, http.User.GetUserId(), ct))
        {
            return TypedResults.NotFound();
        }

        var take = Math.Clamp(limit ?? DefaultPageSize, 1, MaxPageSize);
        var query = db.Messages.AsNoTracking().Where(m => m.ConversationId == id);
        if (before is { } cursor)
        {
            // IDs are UUIDv7, so "older than the cursor" is "smaller ID".
            query = query.Where(m => m.Id.CompareTo(cursor) < 0);
        }

        var newestFirst = await query
            .OrderByDescending(m => m.Id)
            .Take(take + 1)
            .Select(MessageDto.Projection)
            .ToListAsync(ct);

        var hasMore = newestFirst.Count > take;
        var page = newestFirst.Take(take).Reverse().ToList();

        var authorIds = page.Select(m => m.AuthorId).Distinct().ToList();
        var authors = await db.Users.AsNoTracking()
            .Where(u => authorIds.Contains(u.Id))
            .Select(u => new UserDto(u.Id, u.Username, u.DisplayName))
            .ToListAsync(ct);
        return TypedResults.Ok(new MessagePage(page, authors, hasMore));
    }

    /// <summary>
    /// Sends a message. The sender has then read the conversation up to it.
    /// </summary>
    private static async Task<Results<Created<MessageDto>, NotFound, ValidationProblem>> SendMessageAsync(
        Guid id, SendMessageRequest request, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            return TypedResults.NotFound();
        }

        var content = (request.Content ?? "").Trim();
        var attachmentIds = (request.AttachmentIds ?? []).Distinct().ToList();
        var errors = new Dictionary<string, string[]>();
        if (MessageEndpoints.ContentError(content, hasAttachments: attachmentIds.Count > 0) is { } contentError)
        {
            errors["content"] = [contentError];
        }

        if (attachmentIds.Count > MessageEndpoints.MaxAttachments)
        {
            errors["attachmentIds"] = [$"Use at most {MessageEndpoints.MaxAttachments} files."];
        }

        if (request.Nonce?.Length > MaxNonceLength)
        {
            errors["nonce"] = [$"Use at most {MaxNonceLength} characters."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var message = new Message { ConversationId = id, AuthorId = userId, Content = content };

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            db.Messages.Add(message);
            await db.SaveChangesAsync(ct);
            if (!await db.AttachToMessageAsync(attachmentIds, message.Id, userId, ct))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["attachmentIds"] = ["Some of these files don't exist or were sent already."],
                });
            }

            await db.Conversations
                .Where(c => c.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastActivityAt, message.CreatedAt), ct);
            await db.AdvanceReadPositionAsync(id, userId, message.Id, ct);
            await transaction.CommitAsync(ct);
        }

        // From here on nothing is cancellable: the message is saved, so members must hear about it.
        var attachments = attachmentIds.Count > 0 ? await db.AttachmentsOfAsync(message.Id, CancellationToken.None) : [];
        var dto = new MessageDto(message.Id, id, userId, message.Content, attachments, message.CreatedAt, Nonce: request.Nonce);
        var memberIds = await db.MemberIdsAsync(id, CancellationToken.None);
        await gateway.SendToUsersAsync(memberIds, GatewayEnvelope.Create(GatewayEvents.MessageCreated, dto), CancellationToken.None);

        return TypedResults.Created($"/conversations/{id}/messages/{message.Id}", dto);
    }

    /// <summary>
    /// Marks everything up to the message as read. The position only moves forward, and only to a message that
    /// exists, so a message that was just deleted still marks the ones before it.
    /// </summary>
    private static async Task<Results<NoContent, NotFound>> MarkReadAsync(
        Guid id, MarkReadRequest request, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            return TypedResults.NotFound();
        }

        var newest = await db.Messages
            .Where(m => m.ConversationId == id && m.Id.CompareTo(request.MessageId) <= 0)
            .OrderByDescending(m => m.Id)
            .Select(m => (Guid?)m.Id)
            .FirstOrDefaultAsync(ct);
        if (newest is { } messageId && await db.AdvanceReadPositionAsync(id, userId, messageId, ct))
        {
            // The user's other devices clear their badge too.
            await gateway.SendConversationAsync(db, GatewayEvents.ConversationUpdated, id, [userId]);
        }

        return TypedResults.NoContent();
    }

    private static string DirectKey(Guid a, Guid b) => a.CompareTo(b) < 0 ? $"{a}:{b}" : $"{b}:{a}";
}
