using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Authorize]
public sealed class PinsController(PinService pins) : ControllerBase
{
    [HttpGet("conversations/{conversationId:guid}/pins")]
    public Task<PinnedMessages> List(Guid conversationId, CancellationToken ct) =>
        pins.ListAsync(conversationId, User.GetUserId(), ct);

    [HttpPut("messages/{messageId:guid}/pin")]
    public async Task<NoContentResult> Pin(Guid messageId, CancellationToken ct)
    {
        await pins.PinAsync(messageId, User.GetUserId(), ct);
        return NoContent();
    }

    [HttpDelete("messages/{messageId:guid}/pin")]
    public async Task<NoContentResult> Unpin(Guid messageId, CancellationToken ct)
    {
        await pins.UnpinAsync(messageId, User.GetUserId(), ct);
        return NoContent();
    }
}
