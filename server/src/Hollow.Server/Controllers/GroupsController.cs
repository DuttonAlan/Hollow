using Hollow.Server.Contracts;
using Hollow.Server.Controllers.Filters;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("conversations")]
[Authorize]
public sealed class GroupsController(GroupService groups) : ControllerBase
{
    [HttpPost("group")]
    public async Task<ActionResult<ConversationDto>> Create(CreateGroupRequest request, CancellationToken ct)
    {
        var conversation = await groups.CreateAsync(User.GetUserId(), request, ct);
        return Created($"/conversations/{conversation.Id}", conversation);
    }

    [HttpPatch("{id:guid}")]
    public Task<ConversationDto> Rename(Guid id, RenameGroupRequest request, CancellationToken ct) =>
        groups.RenameAsync(id, User.GetUserId(), request, ct);

    [HttpPut("{id:guid}/avatar")]
    [TypeFilter<UploadSizeLimitFilter>]
    public async Task<ConversationDto> SetAvatar(Guid id, IFormFile file, [FromForm] AvatarCrop crop, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        return await groups.SetAvatarAsync(id, User.GetUserId(), content, crop, ct);
    }

    [HttpDelete("{id:guid}/avatar")]
    public Task<ConversationDto> RemoveAvatar(Guid id, CancellationToken ct) =>
        groups.RemoveAvatarAsync(id, User.GetUserId(), ct);

    [HttpPost("{id:guid}/members")]
    public Task<ConversationDto> AddMembers(Guid id, AddMembersRequest request, CancellationToken ct) =>
        groups.AddMembersAsync(id, User.GetUserId(), request, ct);

    [HttpDelete("{id:guid}/members/{memberId:guid}")]
    public async Task<NoContentResult> RemoveMember(Guid id, Guid memberId, CancellationToken ct)
    {
        await groups.RemoveMemberAsync(id, memberId, User.GetUserId(), ct);
        return NoContent();
    }
}
