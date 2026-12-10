using Hollow.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Conversations;

public static class ConversationQueries
{
    /// <summary>
    /// The user's conversations, most recently active first.
    /// </summary>
    public static Task<List<ConversationDto>> ListForUserAsync(this HollowDbContext db, Guid userId, CancellationToken ct) =>
        db.Conversations.AsNoTracking()
            .Where(c => c.Members.Any(m => m.UserId == userId))
            .OrderByDescending(c => c.LastActivityAt)
            .Select(ConversationDto.Projection)
            .ToListAsync(ct);

    public static Task<ConversationDto?> FindForUserAsync(this HollowDbContext db, Guid conversationId, Guid userId, CancellationToken ct) =>
        db.Conversations.AsNoTracking()
            .Where(c => c.Id == conversationId && c.Members.Any(m => m.UserId == userId))
            .Select(ConversationDto.Projection)
            .FirstOrDefaultAsync(ct);

    public static Task<bool> IsMemberAsync(this HollowDbContext db, Guid conversationId, Guid userId, CancellationToken ct) =>
        db.ConversationMembers.AnyAsync(m => m.ConversationId == conversationId && m.UserId == userId, ct);
}
