using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Listing conversations, opening direct ones, marking them as read, muting and hiding them. Conversations the caller is not
/// a member of count as not found, so their existence isn't revealed.
/// </summary>
public sealed class ConversationService(HollowDbContext db, ConnectionRegistry gateway)
{
    public Task<List<ConversationDto>> ListAsync(Guid userId, CancellationToken ct) => db.ListForUserAsync(userId, ct);

    /// <summary>
    /// Returns the direct conversation with the other user, creating it first if there is none.
    /// </summary>
    public async Task<(ConversationDto Conversation, bool Created)> OpenDirectAsync(
        Guid userId, CreateDirectRequest request, CancellationToken ct)
    {
        if (request.UserId == userId)
        {
            throw new ValidationException("userId", "You can't start a direct conversation with yourself.");
        }

        if (!await db.Users.AnyAsync(u => u.Id == request.UserId, ct))
        {
            throw new NotFoundException();
        }

        var key = DirectKey(userId, request.UserId);
        var existing = await db.Conversations.Where(c => c.DirectKey == key).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
        if (existing is { } existingId)
        {
            return ((await db.FindForUserAsync(existingId, userId, ct))!, Created: false);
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
            return ((await db.FindForUserAsync(winner, userId, ct))!, Created: false);
        }

        var dto = (await db.FindForUserAsync(conversation.Id, userId, ct))!;
        await gateway.SendToUsersAsync(
            [userId, request.UserId],
            GatewayEnvelope.Create(GatewayEvents.ConversationCreated, dto),
            CancellationToken.None);

        return (dto, Created: true);
    }

    /// <summary>
    /// Marks everything up to the message as read. The position only moves forward, and only to a message that
    /// exists, so a message that was just deleted still marks the ones before it.
    /// </summary>
    public async Task MarkReadAsync(Guid id, Guid userId, MarkReadRequest request, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            throw new NotFoundException();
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
    }

    /// <summary>
    /// Marks every conversation of the user as read up to its newest message. The user's other devices get each
    /// conversation that changed.
    /// </summary>
    public async Task MarkAllReadAsync(Guid userId, CancellationToken ct)
    {
        var newest = await db.ConversationMembers
            .Where(m => m.UserId == userId)
            .Select(m => new
            {
                m.ConversationId,
                MessageId = m.Conversation.Messages.OrderByDescending(x => x.Id).Select(x => (Guid?)x.Id).FirstOrDefault(),
            })
            .ToListAsync(ct);

        var changed = new List<Guid>();
        foreach (var (conversationId, messageId) in newest.Select(n => (n.ConversationId, n.MessageId)))
        {
            if (messageId is { } id && await db.AdvanceReadPositionAsync(conversationId, userId, id, ct))
            {
                changed.Add(conversationId);
            }
        }

        foreach (var conversationId in changed)
        {
            await gateway.SendConversationAsync(db, GatewayEvents.ConversationUpdated, conversationId, [userId]);
        }
    }

    /// <summary>
    /// Turns notifications for the conversation off or on again, for this member only.
    /// </summary>
    public async Task SetMutedAsync(Guid id, Guid userId, MuteRequest request, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            throw new NotFoundException();
        }

        var changed = await db.ConversationMembers
            .Where(m => m.ConversationId == id && m.UserId == userId && m.IsMuted != request.Muted)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsMuted, request.Muted), ct);
        if (changed > 0)
        {
            await gateway.SendConversationAsync(db, GatewayEvents.ConversationUpdated, id, [userId]);
        }
    }

    /// <summary>
    /// Removes the conversation from this member's list, or puts it back. Nothing is deleted, and the next message
    /// shows it again.
    /// </summary>
    public async Task SetHiddenAsync(Guid id, Guid userId, HideRequest request, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(id, userId, ct))
        {
            throw new NotFoundException();
        }

        var changed = await db.ConversationMembers
            .Where(m => m.ConversationId == id && m.UserId == userId && m.IsHidden != request.Hidden)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsHidden, request.Hidden), ct);
        if (changed > 0)
        {
            await gateway.SendConversationAsync(db, GatewayEvents.ConversationUpdated, id, [userId]);
        }
    }

    private static string DirectKey(Guid a, Guid b) => a.CompareTo(b) < 0 ? $"{a}:{b}" : $"{b}:{a}";
}
