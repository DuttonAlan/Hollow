using System.Linq.Expressions;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// The images sent in a conversation, as one place to browse them. Only images with a thumbnail count; other files
/// stay in their messages.
/// </summary>
public sealed class GalleryService(HollowDbContext db)
{
    public const int DefaultPageSize = 48;
    public const int MaxPageSize = 100;

    private static readonly Expression<Func<Attachment, GalleryImage>> Projection = a => new GalleryImage(
        new AttachmentDto(a.Id, a.FileName, a.ContentType, a.SizeBytes, a.Width, a.Height),
        a.Message!.Id,
        a.Message.AuthorId,
        a.Message.CreatedAt);

    /// <summary>
    /// The newest images, or those of messages before the <paramref name="before"/> message ID. A page can hold a
    /// few more than <paramref name="limit"/>, so that it ends with all images of its last message.
    /// </summary>
    public async Task<GalleryPage> ListAsync(
        Guid conversationId, Guid userId, Guid? before, int? limit, CancellationToken ct)
    {
        if (!await db.IsMemberAsync(conversationId, userId, ct))
        {
            throw new NotFoundException();
        }

        var images = db.Attachments.AsNoTracking()
            .Where(a => a.Width != null && a.Message!.ConversationId == conversationId);
        if (before is { } cursor)
        {
            images = images.Where(a => a.Message!.Id.CompareTo(cursor) < 0);
        }

        var take = Math.Clamp(limit ?? DefaultPageSize, 1, MaxPageSize);
        var page = await Ordered(images).Take(take + 1).Select(Projection).ToListAsync(ct);
        var hasMore = page.Count > take;
        if (hasMore)
        {
            page.RemoveAt(take);
            var last = page[^1];
            var rest = await Ordered(images.Where(a => a.Message!.Id == last.MessageId))
                .Skip(page.Count(i => i.MessageId == last.MessageId))
                .Select(Projection)
                .ToListAsync(ct);
            page.AddRange(rest);
            hasMore = await images.AnyAsync(a => a.Message!.Id.CompareTo(last.MessageId) < 0, ct);
        }

        var authorIds = page.Select(i => i.AuthorId).Distinct().ToList();
        var users = await db.Users.AsNoTracking()
            .Where(u => authorIds.Contains(u.Id))
            .Select(UserDto.Projection)
            .ToListAsync(ct);
        return new GalleryPage(page, users, hasMore);
    }

    private static IOrderedQueryable<Attachment> Ordered(IQueryable<Attachment> images) =>
        images.OrderByDescending(a => a.Message!.Id).ThenBy(a => a.Position);
}
