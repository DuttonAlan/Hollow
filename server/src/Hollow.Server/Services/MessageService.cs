using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Reading and sending messages, and editing and deleting them for their author only. Messages in conversations the
/// caller is not a member of count as not found, also for their author.
/// </summary>
public sealed class MessageService(HollowDbContext db, ConnectionRegistry gateway, AttachmentCleaner cleaner)
{
    public const int MaxContentLength = 4000;
    public const int MaxAttachments = 10;
    public const int MaxNonceLength = 64;
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    /// <summary>
    /// Messages before the <paramref name="before"/> message ID (or the newest), oldest first, with the authors of
    /// these messages and of the ones they answer.
    /// </summary>
    public async Task<MessagePage> ListAsync(Guid conversationId, Guid userId, Guid? before, int? limit, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(conversationId, userId, ct))
        {
            throw new NotFoundException();
        }

        var take = Math.Clamp(limit ?? DefaultPageSize, 1, MaxPageSize);
        var query = db.Messages.AsNoTracking().Where(m => m.ConversationId == conversationId);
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

        var authorIds = page.Select(m => m.AuthorId)
            .Concat(page.Select(m => m.ReplyTo?.AuthorId).OfType<Guid>())
            .Distinct()
            .ToList();
        var authors = await db.Users.AsNoTracking()
            .Where(u => authorIds.Contains(u.Id))
            .Select(UserDto.Projection)
            .ToListAsync(ct);
        return new MessagePage(page, authors, hasMore);
    }

    /// <summary>
    /// Sends a message. The sender has then read the conversation up to it.
    /// </summary>
    public async Task<MessageDto> SendAsync(Guid conversationId, Guid userId, SendMessageRequest request, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(conversationId, userId, ct))
        {
            throw new NotFoundException();
        }

        var content = (request.Content ?? "").Trim();
        var attachmentIds = (request.AttachmentIds ?? []).Distinct().ToList();
        var errors = new Dictionary<string, string[]>();
        if (ContentError(content, hasAttachments: attachmentIds.Count > 0) is { } contentError)
        {
            errors["content"] = [contentError];
        }

        if (attachmentIds.Count > MaxAttachments)
        {
            errors["attachmentIds"] = [$"Use at most {MaxAttachments} files."];
        }

        if (request.Nonce?.Length > MaxNonceLength)
        {
            errors["nonce"] = [$"Use at most {MaxNonceLength} characters."];
        }

        if (request.ReplyToId is { } replyToId
            && !await db.Messages.AnyAsync(m => m.Id == replyToId && m.ConversationId == conversationId, ct))
        {
            errors["replyToId"] = ["This message doesn't exist."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        var message = new Message
        {
            ConversationId = conversationId, AuthorId = userId, Content = content, ReplyToId = request.ReplyToId,
        };

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            db.Messages.Add(message);
            await db.SaveChangesAsync(ct);
            if (!await db.AttachToMessageAsync(attachmentIds, message.Id, userId, ct))
            {
                throw new ValidationException("attachmentIds", "Some of these files don't exist or were sent already.");
            }

            await db.Conversations
                .Where(c => c.Id == conversationId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastActivityAt, message.CreatedAt), ct);
            await db.AdvanceReadPositionAsync(conversationId, userId, message.Id, ct);
            // Clients show it again on message.created.
            await db.ConversationMembers
                .Where(m => m.ConversationId == conversationId && m.IsHidden)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsHidden, false), ct);
            await transaction.CommitAsync(ct);
        }

        // From here on nothing is cancellable: the message is saved, so members must hear about it.
        // Loaded again for its attachments and the message it answers, which may have been deleted meanwhile.
        var saved = await db.Messages.AsNoTracking()
            .Where(m => m.Id == message.Id)
            .Select(MessageDto.Projection)
            .FirstAsync(CancellationToken.None);
        var dto = saved with { Nonce = request.Nonce };
        var memberIds = await db.MemberIdsAsync(conversationId, CancellationToken.None);
        await gateway.SendToUsersAsync(memberIds, GatewayEnvelope.Create(GatewayEvents.MessageCreated, dto), CancellationToken.None);

        return dto;
    }

    public async Task<MessageDto> EditAsync(Guid id, Guid userId, EditMessageRequest request, CancellationToken ct)
    {
        var message = await FindAsync(id, userId, ct);
        if (message is null)
        {
            throw new NotFoundException();
        }

        if (message.AuthorId != userId)
        {
            throw AuthorOnly();
        }

        var content = (request.Content ?? "").Trim();
        if (ContentError(content, hasAttachments: message.Attachments.Count > 0) is { } error)
        {
            throw new ValidationException("content", error);
        }

        if (content == message.Content)
        {
            return message;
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
            throw new NotFoundException();
        }

        await gateway.SendToUsersAsync(
            await db.MemberIdsAsync(message.ConversationId, CancellationToken.None),
            GatewayEnvelope.Create(GatewayEvents.MessageUpdated, edited),
            CancellationToken.None);
        return edited;
    }

    public async Task DeleteAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var message = await FindAsync(id, userId, ct);
        if (message is null)
        {
            throw new NotFoundException();
        }

        if (message.AuthorId != userId)
        {
            throw AuthorOnly();
        }

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var conversation = await db.LockConversationAsync(message.ConversationId, ct);
            var deleted = await db.Messages.Where(m => m.Id == id).ExecuteDeleteAsync(ct);
            if (conversation is null || deleted == 0)
            {
                throw new NotFoundException();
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
    }

    /// <summary>
    /// Text is optional on messages that have attachments.
    /// </summary>
    private static string? ContentError(string content, bool hasAttachments)
    {
        if (hasAttachments)
        {
            return content.Length > MaxContentLength ? $"Use at most {MaxContentLength} characters." : null;
        }

        return content.Length is 0 or > MaxContentLength ? $"Use 1–{MaxContentLength} characters." : null;
    }

    private Task<MessageDto?> FindAsync(Guid id, Guid userId, CancellationToken ct) =>
        db.Messages.AsNoTracking()
            .Where(m => m.Id == id && m.Conversation.Members.Any(member => member.UserId == userId))
            .Select(MessageDto.Projection)
            .FirstOrDefaultAsync(ct);

    private static ForbiddenException AuthorOnly() => new("Only the author can do this.");
}
