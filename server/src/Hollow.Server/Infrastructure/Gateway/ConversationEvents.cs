using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Queries;

namespace Hollow.Server.Infrastructure.Gateway;

public static class ConversationEvents
{
    /// <summary>
    /// Sends the conversation to the given members, each as they see it. Users who aren't members are skipped.
    /// Not cancellable: the change is already saved, so members must hear about it even if the caller hung up.
    /// </summary>
    public static async Task SendConversationAsync(
        this ConnectionRegistry gateway, HollowDbContext db, string eventType, Guid conversationId, IEnumerable<Guid> userIds)
    {
        foreach (var userId in userIds.Where(gateway.IsOnline))
        {
            if (await db.FindForUserAsync(conversationId, userId, CancellationToken.None) is { } conversation)
            {
                await gateway.SendToUserAsync(userId, GatewayEnvelope.Create(eventType, conversation), CancellationToken.None);
            }
        }
    }
}
