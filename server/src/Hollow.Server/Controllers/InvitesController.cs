using Hollow.Server.Contracts;
using Hollow.Server.Controllers.Filters;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("invites")]
[Authorize]
[TypeFilter<ManageInvitesFilter>]
public sealed class InvitesController(InviteService invites) : ControllerBase
{
    [HttpGet]
    public Task<List<InviteDto>> List(CancellationToken ct) => invites.ListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<InviteDto>> Create(CreateInviteRequest request, CancellationToken ct)
    {
        var invite = await invites.CreateAsync(User.GetUserId(), request, ct);
        return Created($"/invites/{invite.Id}", invite);
    }

    [HttpDelete("{id:guid}")]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken ct)
    {
        await invites.DeleteAsync(id, ct);
        return NoContent();
    }
}
