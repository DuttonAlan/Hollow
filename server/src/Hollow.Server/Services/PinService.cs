using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Messages pinned to their conversation, so they are easy to find again. Any member can pin and unpin any message.
/// Pinning one that is pinned already or unpinning one that isn't changes nothing and sends no event.
/// </summary>
public sealed class PinService(HollowDbContext db, ConnectionRegistry gateway)
{
    public const int MaxPinsPerConversation = 50;

    public async Task<PinnedMessages> ListAsync(Guid conversationId, Guid userId, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(conversationId, userId, ct))
        {
            throw new NotFoundException();
        }

        var messages = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.PinnedAt != null)
            .OrderByDescending(m => m.PinnedAt)
            .ThenByDescending(m => m.Id)
            .Select(MessageDto.Projection)
            .ToListAsync(ct);
        return new PinnedMessages(messages, await db.UsersOfMessagesAsync(messages, ct));
    }

    public async Task PinAsync(Guid messageId, Guid userId, CancellationToken ct)
    {
        var conversationId = await FindConversationAsync(messageId, userId, ct);
        // Postgres keeps microseconds, so the event must carry the time as it will be read back.
        var now = DateTimeOffset.UtcNow;
        var pin = new PinDto(userId, now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)));
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            // One after another, so two members can't both take the last free place.
            await db.LockConversationAsync(conversationId, ct);
            var pinned = await db.Messages
                .Where(m => m.Id == messageId)
                .Select(m => (bool?)(m.PinnedAt != null))
                .FirstOrDefaultAsync(ct);
            switch (pinned)
            {
                case null:
                    // Deleted in the meantime.
                    throw new NotFoundException();
                case true:
                    return;
            }

            if (await db.Messages.CountAsync(m => m.ConversationId == conversationId && m.PinnedAt != null, ct)
                >= MaxPinsPerConversation)
            {
                throw new ValidationException(
                    "messageId", $"A conversation can have at most {MaxPinsPerConversation} pinned messages. Unpin one first.");
            }

            await db.Messages
                .Where(m => m.Id == messageId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.PinnedAt, pin.PinnedAt)
                    .SetProperty(m => m.PinnedById, pin.UserId), ct);
            await transaction.CommitAsync(ct);
        }

        await SendAsync(GatewayEvents.MessagePinned, new MessagePinData(conversationId, messageId, pin));
    }

    public async Task UnpinAsync(Guid messageId, Guid userId, CancellationToken ct)
    {
        var conversationId = await FindConversationAsync(messageId, userId, ct);
        var unpinned = await db.Messages
            .Where(m => m.Id == messageId && m.PinnedAt != null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.PinnedAt, (DateTimeOffset?)null)
                .SetProperty(m => m.PinnedById, (Guid?)null), ct);
        if (unpinned > 0)
        {
            await SendAsync(GatewayEvents.MessageUnpinned, new MessagePinData(conversationId, messageId, null));
        }
    }

    /// <summary>
    /// The conversation of the message, if the user is a member of it.
    /// </summary>
    private async Task<Guid> FindConversationAsync(Guid messageId, Guid userId, CancellationToken ct)
    {
        var conversationId = await db.Messages
            .Where(m => m.Id == messageId && m.Conversation.Members.Any(member => member.UserId == userId))
            .Select(m => (Guid?)m.ConversationId)
            .FirstOrDefaultAsync(ct);
        return conversationId ?? throw new NotFoundException();
    }

    /// <summary>
    /// Not cancellable: the change is saved, so members must hear about it.
    /// </summary>
    private async Task SendAsync(string eventType, MessagePinData data)
    {
        var memberIds = await db.MemberIdsAsync(data.ConversationId, CancellationToken.None);
        await gateway.SendToUsersAsync(memberIds, GatewayEnvelope.Create(eventType, data), CancellationToken.None);
    }
}
