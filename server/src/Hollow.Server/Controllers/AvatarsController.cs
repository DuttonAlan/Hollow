using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("avatars")]
[Authorize]
public sealed class AvatarsController(AvatarService avatars) : ControllerBase
{
    /// <summary>
    /// A picture never changes, so clients may keep it as long as they like.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<FileStreamResult> Get(Guid id, CancellationToken ct)
    {
        var content = await avatars.OpenAsync(id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(content, "image/webp");
    }
}
