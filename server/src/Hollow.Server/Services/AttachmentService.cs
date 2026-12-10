using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services.Exceptions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services;

/// <summary>
/// A stored file that is open for reading. <see cref="Inline"/> files may be shown, others only saved.
/// <see cref="Version"/> identifies the content for caching.
/// </summary>
public sealed record AttachmentContent(Stream Content, string ContentType, string FileName, bool Inline, string Version);

/// <summary>
/// Uploading and opening files. A file is uploaded first and then sent with a message. Files the caller may not
/// open count as not found, like conversations.
/// </summary>
public sealed class AttachmentService(
    HollowDbContext db, IFileStore files, ImageProcessor images, DownloadLinks links, IOptions<AttachmentOptions> options)
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public async Task<AttachmentDto> UploadAsync(Guid userId, string originalFileName, Stream upload, CancellationToken ct)
    {
        if (upload.Length > options.Value.MaxFileBytes)
        {
            throw new FileTooLargeException();
        }

        var fileName = FileNames.Clean(originalFileName);
        if (ImageMetadata.Detect(upload) is not { } format)
        {
            // By the name, not the client's claim. Browsers never run these: they are only offered for saving.
            var contentType = ContentTypes.TryGetContentType(fileName, out var known) ? known : "application/octet-stream";
            return await StoreAsync(upload, contentType, thumbnail: null);
        }

        await using var image = new FileStream(
            Path.Combine(Path.GetTempPath(), $"hollow-{Ids.New():N}"),
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            bufferSize: 64 * 1024,
            FileOptions.DeleteOnClose);
        Thumbnail? thumbnail;
        try
        {
            thumbnail = await images.ProcessAsync(upload, image, format, ct);
        }
        catch (InvalidDataException)
        {
            // Storing it as it is could give away its metadata.
            throw new ValidationException("file", "This image is damaged.");
        }

        return await StoreAsync(image, ContentTypeOf(format), thumbnail);

        async Task<AttachmentDto> StoreAsync(Stream content, string contentType, Thumbnail? thumbnail)
        {
            var id = Ids.New();
            var key = id.ToString("N");
            var attachment = new Attachment
            {
                Id = id,
                UploaderId = userId,
                FileName = fileName,
                ContentType = contentType,
                SizeBytes = content.Length,
                Width = thumbnail?.Width,
                Height = thumbnail?.Height,
                // Spread over folders by the random end of the ID; its start is the time.
                StorageKey = $"{key[^2..]}/{key}",
            };

            try
            {
                await files.SaveAsync(attachment.StorageKey, content, ct);
                if (thumbnail is not null)
                {
                    using var webp = new MemoryStream(thumbnail.Webp);
                    await files.SaveAsync(attachment.ThumbnailKey, webp, ct);
                }

                db.Attachments.Add(attachment);
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                await files.DeleteAsync(attachment.StorageKey, CancellationToken.None);
                await files.DeleteAsync(attachment.ThumbnailKey, CancellationToken.None);
                throw;
            }

            return AttachmentDto.From(attachment);
        }
    }

    public async Task<AttachmentContent> OpenAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var attachment = await FindAsync(id, userId, ct);
        return await OpenFileAsync(attachment, inline: attachment.IsImage, ct);
    }

    public async Task<AttachmentContent> OpenThumbnailAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var attachment = await FindAsync(id, userId, ct);
        if (!attachment.IsImage || await files.OpenReadAsync(attachment.ThumbnailKey, ct) is not { } content)
        {
            throw new NotFoundException();
        }

        var fileName = Path.ChangeExtension(attachment.FileName, ".webp");
        return new AttachmentContent(content, "image/webp", fileName, Inline: true, $"{id:N}-thumbnail");
    }

    /// <summary>
    /// A link that downloads the file without an access token, for a minute.
    /// </summary>
    public async Task<DownloadLinkDto> CreateLinkAsync(Guid id, Guid userId, CancellationToken ct)
    {
        await FindAsync(id, userId, ct);
        return links.Create(id);
    }

    /// <summary>
    /// Opens the file for anyone who has a valid link from <see cref="CreateLinkAsync"/>.
    /// </summary>
    public async Task<AttachmentContent> OpenLinkAsync(Guid id, long? expires, string? signature, CancellationToken ct)
    {
        if (!links.IsValid(id, expires ?? 0, signature ?? "")
            || await db.Attachments.FindAsync([id], ct) is not { } attachment)
        {
            throw new NotFoundException();
        }

        return await OpenFileAsync(attachment, inline: false, ct);
    }

    private async Task<Attachment> FindAsync(Guid id, Guid userId, CancellationToken ct) =>
        await db.FindAttachmentForUserAsync(id, userId, ct) ?? throw new NotFoundException();

    private async Task<AttachmentContent> OpenFileAsync(Attachment attachment, bool inline, CancellationToken ct)
    {
        var content = await files.OpenReadAsync(attachment.StorageKey, ct) ?? throw new NotFoundException();
        return new AttachmentContent(content, attachment.ContentType, attachment.FileName, inline, $"{attachment.Id:N}");
    }

    private static string ContentTypeOf(ImageFormat format) => format switch
    {
        ImageFormat.Jpeg => "image/jpeg",
        ImageFormat.Png => "image/png",
        ImageFormat.Gif => "image/gif",
        ImageFormat.Webp => "image/webp",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
