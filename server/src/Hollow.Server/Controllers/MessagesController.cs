using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Authorize]
public sealed class MessagesController(MessageService messages) : ControllerBase
{
    [HttpGet("conversations/{conversationId:guid}/messages")]
    public Task<MessagePage> List(
        Guid conversationId, Guid? before, Guid? after, Guid? around, int? limit, CancellationToken ct) =>
        messages.ListAsync(conversationId, User.GetUserId(), new MessageCursor(before, after, around), limit, ct);

    [HttpPost("conversations/{conversationId:guid}/messages")]
    public async Task<ActionResult<MessageDto>> Send(Guid conversationId, SendMessageRequest request, CancellationToken ct)
    {
        var message = await messages.SendAsync(conversationId, User.GetUserId(), request, ct);
        return Created($"/conversations/{conversationId}/messages/{message.Id}", message);
    }

    [HttpPatch("messages/{id:guid}")]
    public Task<MessageDto> Edit(Guid id, EditMessageRequest request, CancellationToken ct) =>
        messages.EditAsync(id, User.GetUserId(), request, ct);

    [HttpDelete("messages/{id:guid}")]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken ct)
    {
        await messages.DeleteAsync(id, User.GetUserId(), ct);
        return NoContent();
    }
}
