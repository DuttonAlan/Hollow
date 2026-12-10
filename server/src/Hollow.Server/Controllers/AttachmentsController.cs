using Hollow.Server.Contracts;
using Hollow.Server.Controllers.Filters;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("attachments")]
[Authorize]
public sealed class AttachmentsController(AttachmentService attachments) : ControllerBase
{
    [HttpPost]
    [TypeFilter<UploadSizeLimitFilter>]
    public async Task<ActionResult<AttachmentDto>> Upload(IFormFile file, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        var attachment = await attachments.UploadAsync(User.GetUserId(), file.FileName, content, ct);
        return Created($"/attachments/{attachment.Id}", attachment);
    }

    [HttpGet("{id:guid}")]
    public async Task<FileStreamResult> Get(Guid id, CancellationToken ct) =>
        Serve(await attachments.OpenAsync(id, User.GetUserId(), ct));

    [HttpGet("{id:guid}/thumbnail")]
    public async Task<FileStreamResult> GetThumbnail(Guid id, CancellationToken ct) =>
        Serve(await attachments.OpenThumbnailAsync(id, User.GetUserId(), ct));

    [HttpPost("{id:guid}/link")]
    public Task<DownloadLinkDto> CreateLink(Guid id, CancellationToken ct) =>
        attachments.CreateLinkAsync(id, User.GetUserId(), ct);

    [HttpGet("{id:guid}/download")]
    [AllowAnonymous]
    public async Task<FileStreamResult> Download(Guid id, long? expires, string? signature, CancellationToken ct) =>
        Serve(await attachments.OpenLinkAsync(id, expires, signature, ct));

    /// <summary>
    /// Clients may keep a copy but have to ask each time before using it, so access is always checked. Browsers
    /// must take the content type as it is and, unless the file is inline, save it instead of showing it.
    /// </summary>
    private FileStreamResult Serve(AttachmentContent file)
    {
        var disposition = new ContentDispositionHeaderValue(file.Inline ? "inline" : "attachment");
        disposition.SetHttpFileName(file.FileName);
        Response.Headers.ContentDisposition = disposition.ToString();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-cache";
        return File(
            file.Content,
            file.ContentType,
            lastModified: null,
            entityTag: new EntityTagHeaderValue($"\"{file.Version}\""),
            enableRangeProcessing: true);
    }
}
