using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
public sealed class CallsController(CallService calls) : ControllerBase
{
    private const int MaxWebhookBytes = 1024 * 1024;

    [HttpPost("conversations/{id:guid}/call/token")]
    [Authorize]
    public Task<CallTokenDto> CreateToken(Guid id, CancellationToken ct) => calls.CreateTokenAsync(id, User.GetUserId(), ct);

    /// <summary>
    /// Called by LiveKit, which signs its requests instead of signing in. The signature covers the exact bytes of the
    /// body, so it is read as it is.
    /// </summary>
    [HttpPost("livekit/webhook")]
    [RequestSizeLimit(MaxWebhookBytes)]
    public async Task<OkResult> Webhook(CancellationToken ct)
    {
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, ct);
        await calls.HandleWebhookAsync(Request.Headers.Authorization, body.ToArray(), ct);
        return Ok();
    }
}
