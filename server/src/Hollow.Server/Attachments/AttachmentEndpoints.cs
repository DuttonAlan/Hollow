using Hollow.Server.Auth;
using Hollow.Server.Data;
using Hollow.Server.Data.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Hollow.Server.Attachments;

/// <summary>
/// Uploading and opening files. A file is uploaded first and then sent with a message. Files the caller may not
/// open answer 404, like conversations.
/// </summary>
public static class AttachmentEndpoints
{
    /// <summary>
    /// Room for the multipart headers around the file.
    /// </summary>
    private const long MultipartOverheadBytes = 64 * 1024;

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public static IEndpointRouteBuilder MapAttachmentEndpoints(this IEndpointRouteBuilder app)
    {
        var maxRequestBytes =
            app.ServiceProvider.GetRequiredService<IOptions<AttachmentOptions>>().Value.MaxFileBytes + MultipartOverheadBytes;

        var group = app.MapGroup("/attachments").RequireAuthorization();
        group.MapPost("/", UploadAsync)
            .WithMetadata(new RequestSizeLimitAttribute(maxRequestBytes))
            .WithFormOptions(multipartBodyLengthLimit: maxRequestBytes)
            // Requests are authorized by a header that other sites can't send, not by a cookie.
            .DisableAntiforgery();
        group.MapGet("/{id:guid}", GetAsync);
        group.MapGet("/{id:guid}/thumbnail", GetThumbnailAsync);
        group.MapPost("/{id:guid}/link", CreateLinkAsync);
        group.MapGet("/{id:guid}/download", DownloadAsync).AllowAnonymous();
        return app;
    }

    private static async Task<Results<Created<AttachmentDto>, ValidationProblem, ProblemHttpResult>> UploadAsync(
        IFormFile file,
        HttpContext http,
        HollowDbContext db,
        IFileStore files,
        ImageProcessor images,
        IOptions<AttachmentOptions> options,
        CancellationToken ct)
    {
        if (file.Length > options.Value.MaxFileBytes)
        {
            return TypedResults.Problem("This file is too large.", statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        var fileName = FileNames.Clean(file.FileName);
        await using var upload = file.OpenReadStream();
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
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["file"] = ["This image is damaged."] });
        }

        return await StoreAsync(image, ContentTypeOf(format), thumbnail);

        async Task<Created<AttachmentDto>> StoreAsync(Stream content, string contentType, Thumbnail? thumbnail)
        {
            var id = Ids.New();
            var key = id.ToString("N");
            var attachment = new Attachment
            {
                Id = id,
                UploaderId = http.User.GetUserId(),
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

            return TypedResults.Created($"/attachments/{id}", AttachmentDto.From(attachment));
        }
    }

    private static async Task<Results<FileStreamHttpResult, NotFound>> GetAsync(
        Guid id, HttpContext http, HollowDbContext db, IFileStore files, CancellationToken ct)
    {
        var attachment = await db.FindAttachmentForUserAsync(id, http.User.GetUserId(), ct);
        if (attachment is null || await files.OpenReadAsync(attachment.StorageKey, ct) is not { } content)
        {
            return TypedResults.NotFound();
        }

        return Serve(http, content, attachment.ContentType, attachment.FileName, inline: attachment.IsImage, $"\"{id:N}\"");
    }

    private static async Task<Results<FileStreamHttpResult, NotFound>> GetThumbnailAsync(
        Guid id, HttpContext http, HollowDbContext db, IFileStore files, CancellationToken ct)
    {
        var attachment = await db.FindAttachmentForUserAsync(id, http.User.GetUserId(), ct);
        if (attachment is not { IsImage: true } || await files.OpenReadAsync(attachment.ThumbnailKey, ct) is not { } content)
        {
            return TypedResults.NotFound();
        }

        var fileName = Path.ChangeExtension(attachment.FileName, ".webp");
        return Serve(http, content, "image/webp", fileName, inline: true, $"\"{id:N}-thumbnail\"");
    }

    /// <summary>
    /// A link that downloads the file without an access token, for a minute.
    /// </summary>
    private static async Task<Results<Ok<DownloadLinkDto>, NotFound>> CreateLinkAsync(
        Guid id, HttpContext http, HollowDbContext db, DownloadLinks links, CancellationToken ct) =>
        await db.FindAttachmentForUserAsync(id, http.User.GetUserId(), ct) is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(links.Create(id));

    private static async Task<Results<FileStreamHttpResult, NotFound>> DownloadAsync(
        Guid id,
        long? expires,
        string? signature,
        HttpContext http,
        HollowDbContext db,
        IFileStore files,
        DownloadLinks links,
        CancellationToken ct)
    {
        if (!links.IsValid(id, expires ?? 0, signature ?? "")
            || await db.Attachments.FindAsync([id], ct) is not { } attachment
            || await files.OpenReadAsync(attachment.StorageKey, ct) is not { } content)
        {
            return TypedResults.NotFound();
        }

        return Serve(http, content, attachment.ContentType, attachment.FileName, inline: false, $"\"{id:N}\"");
    }

    /// <summary>
    /// Clients may keep a copy but have to ask each time before using it, so access is always checked. Browsers
    /// must take the content type as it is and, unless <paramref name="inline"/>, save the file instead of showing it.
    /// </summary>
    private static FileStreamHttpResult Serve(
        HttpContext http, Stream content, string contentType, string fileName, bool inline, string entityTag)
    {
        var disposition = new ContentDispositionHeaderValue(inline ? "inline" : "attachment");
        disposition.SetHttpFileName(fileName);
        http.Response.Headers.ContentDisposition = disposition.ToString();
        http.Response.Headers.XContentTypeOptions = "nosniff";
        http.Response.Headers.CacheControl = "private, no-cache";
        return TypedResults.Stream(content, contentType, entityTag: new EntityTagHeaderValue(entityTag), enableRangeProcessing: true);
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
