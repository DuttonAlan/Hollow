using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Infrastructure.Data.Queries;

public static class AttachmentQueries
{
    /// <summary>
    /// The attachment if the user may open it: as a member of the conversation it was sent in, or as the
    /// uploader while it isn't part of a message.
    /// </summary>
    public static Task<Attachment?> FindAttachmentForUserAsync(this HollowDbContext db, Guid id, Guid userId, CancellationToken ct) =>
        db.Attachments.AsNoTracking()
            .Where(a => a.Id == id && (a.MessageId == null
                ? a.UploaderId == userId
                : a.Message!.Conversation.Members.Any(m => m.UserId == userId)))
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Makes the user's unsent uploads part of the message, in the given order. Returns false if one of them
    /// doesn't exist, belongs to someone else or was sent already; the caller then has to roll back.
    /// </summary>
    public static async Task<bool> AttachToMessageAsync(
        this HollowDbContext db, IReadOnlyList<Guid> attachmentIds, Guid messageId, Guid userId, CancellationToken ct)
    {
        foreach (var (position, id) in attachmentIds.Index())
        {
            var updated = await db.Attachments
                .Where(a => a.Id == id && a.UploaderId == userId && a.MessageId == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.MessageId, messageId)
                    .SetProperty(a => a.Position, position), ct);
            if (updated == 0)
            {
                return false;
            }
        }

        return true;
    }
}
