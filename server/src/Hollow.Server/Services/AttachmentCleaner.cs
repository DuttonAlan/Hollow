using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Deletes attachments that aren't part of a message, with their files.
/// </summary>
public sealed partial class AttachmentCleaner(HollowDbContext db, IFileStore files, ILogger<AttachmentCleaner> logger)
{
    /// <summary>
    /// Deletes those of the attachments that no message uses. A failure is only logged: their messages are gone
    /// already, and the rows that are left are picked up by <see cref="DeleteUnsentAsync"/>.
    /// Not cancellable, as it finishes a deletion that was already saved.
    /// </summary>
    public async Task DeleteAsync(IEnumerable<Guid> attachmentIds)
    {
        foreach (var id in attachmentIds)
        {
            try
            {
                await DeleteOneAsync(id, CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex, id);
            }
        }
    }

    /// <summary>
    /// Deletes the attachments that were uploaded before the given time and that no message uses.
    /// </summary>
    public async Task DeleteUnsentAsync(DateTimeOffset uploadedBefore, CancellationToken ct)
    {
        var ids = await db.Attachments
            .Where(a => a.MessageId == null && a.CreatedAt < uploadedBefore)
            .Select(a => a.Id)
            .ToListAsync(ct);
        await DeleteAsync(ids);
    }

    /// <summary>
    /// The row is locked so the attachment can't be sent meanwhile, and goes last: if the server stops halfway,
    /// the next run still finds it.
    /// </summary>
    private async Task DeleteOneAsync(Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var rows = await db.Attachments
            .FromSql($"SELECT * FROM attachments WHERE id = {id} AND message_id IS NULL FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(ct);
        if (rows is not [var attachment])
        {
            return;
        }

        await files.DeleteAsync(attachment.StorageKey, ct);
        await files.DeleteAsync(attachment.ThumbnailKey, ct);
        await db.Attachments.Where(a => a.Id == id).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete attachment {AttachmentId}")]
    private static partial void LogFailed(ILogger logger, Exception ex, Guid attachmentId);
}
