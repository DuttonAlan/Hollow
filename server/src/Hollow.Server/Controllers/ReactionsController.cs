using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Authorize]
[Route("messages/{messageId:guid}/reactions/{emoji}")]
public sealed class ReactionsController(ReactionService reactions) : ControllerBase
{
    [HttpPut]
    public async Task<NoContentResult> Add(Guid messageId, string emoji, CancellationToken ct)
    {
        await reactions.AddAsync(messageId, User.GetUserId(), emoji, ct);
        return NoContent();
    }

    [HttpDelete]
    public async Task<NoContentResult> Remove(Guid messageId, string emoji, CancellationToken ct)
    {
        await reactions.RemoveAsync(messageId, User.GetUserId(), emoji, ct);
        return NoContent();
    }
}
