using Hollow.Server.Api;
using Hollow.Server.Auth;
using Hollow.Server.Data;
using Hollow.Server.Data.Entities;
using Hollow.Server.Gateway;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Conversations;

public sealed record CreateDirectRequest(Guid UserId);

public sealed record SendMessageRequest(string? Content, string? Nonce);

/// <summary>
/// Conversations and their messages. Conversations the caller is not a member of answer 404,
/// so their existence isn't revealed.
/// </summary>
public static class ConversationEndpoints
{
    public const int MaxContentLength = 4000;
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
            .Select(m => new MessageDto(m.Id, m.ConversationId, m.AuthorId, m.Content, m.CreatedAt, null))
            .ToListAsync(ct);

        var hasMore = newestFirst.Count > take;
        var page = newestFirst.Take(take).Reverse().ToList();
        return TypedResults.Ok(new MessagePage(page, hasMore));
    }

    private static async Task<Results<Created<MessageDto>, NotFound, ValidationProblem>> SendMessageAsync(
        Guid id, SendMessageRequest request, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            return TypedResults.NotFound();
        }

        var content = (request.Content ?? "").Trim();
        var errors = new Dictionary<string, string[]>();
        if (content.Length is 0 or > MaxContentLength)
        {
            errors["content"] = [$"Use 1–{MaxContentLength} characters."];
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
            await db.Conversations
                .Where(c => c.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastActivityAt, message.CreatedAt), ct);
            await transaction.CommitAsync(ct);
        }

        var dto = new MessageDto(message.Id, id, userId, message.Content, message.CreatedAt, request.Nonce);
        var memberIds = await db.ConversationMembers.Where(m => m.ConversationId == id).Select(m => m.UserId).ToListAsync(ct);
        await gateway.SendToUsersAsync(memberIds, GatewayEnvelope.Create(GatewayEvents.MessageCreated, dto), CancellationToken.None);

        return TypedResults.Created($"/conversations/{id}/messages/{message.Id}", dto);
    }

    private static string DirectKey(Guid a, Guid b) => a.CompareTo(b) < 0 ? $"{a}:{b}" : $"{b}:{a}";
}
