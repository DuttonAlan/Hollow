using Hollow.Server.Attachments;
using Hollow.Server.Auth;
using Hollow.Server.Data;
using Hollow.Server.Gateway;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Conversations;

public sealed record EditMessageRequest(string? Content);

/// <summary>
/// Editing and deleting a message, for its author only. Messages in conversations the caller is not a member of
/// answer 404, also to their author.
/// </summary>
public static class MessageEndpoints
{
    public const int MaxContentLength = 4000;
    public const int MaxAttachments = 10;

    public static IEndpointRouteBuilder MapMessageEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/messages").RequireAuthorization();
        group.MapPatch("/{id:guid}", EditAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);
        return app;
    }

    /// <summary>
    /// Text is optional on messages that have attachments.
    /// </summary>
    public static string? ContentError(string content, bool hasAttachments)
    {
        if (hasAttachments)
        {
            return content.Length > MaxContentLength ? $"Use at most {MaxContentLength} characters." : null;
        }

        return content.Length is 0 or > MaxContentLength ? $"Use 1–{MaxContentLength} characters." : null;
    }

    private static async Task<Results<Ok<MessageDto>, NotFound, ProblemHttpResult, ValidationProblem>> EditAsync(
        Guid id, EditMessageRequest request, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var message = await FindAsync(db, id, userId, ct);
        if (message is null)
        {
            return TypedResults.NotFound();
        }

        if (message.AuthorId != userId)
        {
            return AuthorOnly();
        }

        var content = (request.Content ?? "").Trim();
        if (ContentError(content, hasAttachments: message.Attachments.Count > 0) is { } error)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["content"] = [error] });
        }

        if (content == message.Content)
        {
            return TypedResults.Ok(message);
        }

        var edited = message with { Content = content, EditedAt = DateTimeOffset.UtcNow };
        var updated = await db.Messages
            .Where(m => m.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.Content, edited.Content)
                .SetProperty(m => m.EditedAt, edited.EditedAt), ct);
        if (updated == 0)
        {
            // Deleted in the meantime.
            return TypedResults.NotFound();
        }

        await gateway.SendToUsersAsync(
            await db.MemberIdsAsync(message.ConversationId, CancellationToken.None),
            GatewayEnvelope.Create(GatewayEvents.MessageUpdated, edited),
            CancellationToken.None);
        return TypedResults.Ok(edited);
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteAsync(
        Guid id, HttpContext http, HollowDbContext db, ConnectionRegistry gateway, AttachmentCleaner cleaner, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var message = await FindAsync(db, id, userId, ct);
        if (message is null)
        {
            return TypedResults.NotFound();
        }

        if (message.AuthorId != userId)
        {
            return AuthorOnly();
        }

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(message.ConversationId, ct);
            var deleted = await db.Messages.Where(m => m.Id == id).ExecuteDeleteAsync(ct);
            if (conversation is null || deleted == 0)
            {
                return TypedResults.NotFound();
            }

            var newest = await db.Messages
                .Where(m => m.ConversationId == conversation.Id)
                .OrderByDescending(m => m.Id)
                .Select(m => (DateTimeOffset?)m.CreatedAt)
                .FirstOrDefaultAsync(ct);
            conversation.LastActivityAt = newest ?? conversation.CreatedAt;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        // The last message, the order of the list and unread counts may have changed, so the conversation follows.
        var memberIds = await db.MemberIdsAsync(message.ConversationId, CancellationToken.None);
        await gateway.SendToUsersAsync(
            memberIds,
            GatewayEnvelope.Create(GatewayEvents.MessageDeleted, new MessageDeletedData(message.ConversationId, id)),
            CancellationToken.None);
        await gateway.SendConversationAsync(db, GatewayEvents.ConversationUpdated, message.ConversationId, memberIds);
        await cleaner.DeleteAsync(message.Attachments.Select(a => a.Id));
        return TypedResults.NoContent();
    }

    private static Task<MessageDto?> FindAsync(HollowDbContext db, Guid id, Guid userId, CancellationToken ct) =>
        db.Messages.AsNoTracking()
            .Where(m => m.Id == id && m.Conversation.Members.Any(member => member.UserId == userId))
            .Select(MessageDto.Projection)
            .FirstOrDefaultAsync(ct);

    private static ProblemHttpResult AuthorOnly() =>
        TypedResults.Problem("Only the author can do this.", statusCode: StatusCodes.Status403Forbidden);
}
