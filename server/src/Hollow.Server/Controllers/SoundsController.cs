using Hollow.Server.Contracts;
using Hollow.Server.Controllers.Filters;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("sounds")]
[Authorize]
public sealed class SoundsController(SoundService sounds) : ControllerBase
{
    [HttpPost]
    [TypeFilter<UploadSizeLimitFilter>]
    public async Task<SoundDto> Create(IFormFile file, [FromForm] string? name, [FromForm] string? emoji, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        return await sounds.CreateAsync(User.GetUserId(), name, emoji, content, ct);
    }

    /// <summary>
    /// A sound never changes, so clients may keep it as long as they like.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<FileStreamResult> Get(Guid id, CancellationToken ct)
    {
        var content = await sounds.OpenAsync(id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(content, "audio/wav");
    }

    [HttpDelete("{id:guid}")]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken ct)
    {
        await sounds.DeleteAsync(id, ct);
        return NoContent();
    }
}
