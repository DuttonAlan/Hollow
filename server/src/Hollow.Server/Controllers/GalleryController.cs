using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Authorize]
public sealed class GalleryController(GalleryService gallery) : ControllerBase
{
    [HttpGet("conversations/{conversationId:guid}/images")]
    public Task<GalleryPage> List(Guid conversationId, Guid? before, int? limit, CancellationToken ct) =>
        gallery.ListAsync(conversationId, User.GetUserId(), before, limit, ct);
}
