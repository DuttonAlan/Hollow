using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Infrastructure.Data.Queries;

public static class ConversationQueries
{
    /// <summary>
    /// The user's conversations, most recently active first.
    /// </summary>
    public static Task<List<ConversationDto>> ListForUserAsync(this HollowDbContext db, Guid userId, CancellationToken ct) =>
        db.ConversationMembers.AsNoTracking()
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.Conversation.LastActivityAt)
            .Select(ConversationDto.Projection)
            .ToListAsync(ct);

    public static Task<ConversationDto?> FindForUserAsync(this HollowDbContext db, Guid conversationId, Guid userId, CancellationToken ct) =>
        db.ConversationMembers.AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.UserId == userId)
            .Select(ConversationDto.Projection)
            .FirstOrDefaultAsync(ct);

    public static Task<bool> IsMemberAsync(this HollowDbContext db, Guid conversationId, Guid userId, CancellationToken ct) =>
        db.ConversationMembers.AnyAsync(m => m.ConversationId == conversationId && m.UserId == userId, ct);

    public static Task<List<Guid>> MemberIdsAsync(this HollowDbContext db, Guid conversationId, CancellationToken ct) =>
        db.ConversationMembers.Where(m => m.ConversationId == conversationId).Select(m => m.UserId).ToListAsync(ct);

    public static Task<Guid?> NewestMessageIdAsync(this HollowDbContext db, Guid conversationId, CancellationToken ct) =>
        db.Messages
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.Id)
            .Select(m => (Guid?)m.Id)
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Moves the member's read position forward to the message. Returns false if it was already there or further.
    /// </summary>
    public static async Task<bool> AdvanceReadPositionAsync(
        this HollowDbContext db, Guid conversationId, Guid userId, Guid messageId, CancellationToken ct) =>
        await db.ConversationMembers
            .Where(m => m.ConversationId == conversationId && m.UserId == userId
                && (m.LastReadMessageId ?? Guid.Empty).CompareTo(messageId) < 0)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.LastReadMessageId, messageId), ct) > 0;

    /// <summary>
    /// Loads the conversation and locks its row until the transaction ends, so changes to its members,
    /// owner and last activity happen one after another.
    /// </summary>
    public static async Task<Conversation?> LockConversationAsync(this HollowDbContext db, Guid conversationId, CancellationToken ct)
    {
        var rows = await db.Conversations
            .FromSql($"SELECT * FROM conversations WHERE id = {conversationId} FOR UPDATE")
            .ToListAsync(ct);
        return rows.SingleOrDefault();
    }
}
