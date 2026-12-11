using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Route("users")]
[Authorize]
public sealed class UsersController(UserService users) : ControllerBase
{
    [HttpGet("me")]
    public Task<CurrentUserDto> GetCurrent(CancellationToken ct) => users.GetCurrentAsync(User.GetUserId(), ct);

    [HttpGet]
    public Task<List<UserDto>> Search(string? search, int? limit, CancellationToken ct) =>
        users.SearchAsync(User.GetUserId(), search, limit, ct);

    [HttpPut("{id:guid}/pin")]
    public async Task<NoContentResult> Pin(Guid id, CancellationToken ct)
    {
        await users.SetPinnedAsync(User.GetUserId(), id, pinned: true, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}/pin")]
    public async Task<NoContentResult> Unpin(Guid id, CancellationToken ct)
    {
        await users.SetPinnedAsync(User.GetUserId(), id, pinned: false, ct);
        return NoContent();
    }
}
