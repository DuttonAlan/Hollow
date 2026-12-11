using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("conversations")]
[Authorize]
public sealed class ConversationsController(ConversationService conversations) : ControllerBase
{
    [HttpGet]
    public Task<List<ConversationDto>> List(CancellationToken ct) => conversations.ListAsync(User.GetUserId(), ct);

    /// <summary>
    /// Answers 201 if the conversation is new and 200 if it existed already.
    /// </summary>
    [HttpPost("direct")]
    public async Task<ActionResult<ConversationDto>> OpenDirect(CreateDirectRequest request, CancellationToken ct)
    {
        var (conversation, created) = await conversations.OpenDirectAsync(User.GetUserId(), request, ct);
        return created ? Created($"/conversations/{conversation.Id}", conversation) : Ok(conversation);
    }

    [HttpPost("read")]
    public async Task<NoContentResult> MarkAllRead(CancellationToken ct)
    {
        await conversations.MarkAllReadAsync(User.GetUserId(), ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/read")]
    public async Task<NoContentResult> MarkRead(Guid id, MarkReadRequest request, CancellationToken ct)
    {
        await conversations.MarkReadAsync(id, User.GetUserId(), request, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/hide")]
    public async Task<NoContentResult> SetHidden(Guid id, HideRequest request, CancellationToken ct)
    {
        await conversations.SetHiddenAsync(id, User.GetUserId(), request, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/mute")]
    public async Task<NoContentResult> SetMuted(Guid id, MuteRequest request, CancellationToken ct)
    {
        await conversations.SetMutedAsync(id, User.GetUserId(), request, ct);
        return NoContent();
    }
}
