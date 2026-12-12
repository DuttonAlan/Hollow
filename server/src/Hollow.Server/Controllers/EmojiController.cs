using Hollow.Server.Contracts;
using Hollow.Server.Controllers.Filters;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("emoji")]
[Authorize]
public sealed class EmojiController(CustomEmojiService emoji) : ControllerBase
{
    [HttpPost]
    [TypeFilter<UploadSizeLimitFilter>]
    public async Task<CustomEmojiDto> Create(IFormFile file, [FromForm] string? name, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        return await emoji.CreateAsync(User.GetUserId(), name, content, ct);
    }

    /// <summary>
    /// A picture never changes, so clients may keep it as long as they like.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<FileStreamResult> Get(Guid id, CancellationToken ct)
    {
        var (content, contentType) = await emoji.OpenAsync(id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(content, contentType);
    }

    [HttpDelete("{id:guid}")]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken ct)
    {
        await emoji.DeleteAsync(id, ct);
        return NoContent();
    }
}
