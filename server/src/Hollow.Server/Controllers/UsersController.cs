using Hollow.Server.Contracts;
using Hollow.Server.Controllers.Filters;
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

    [HttpPatch("me")]
    public Task<CurrentUserDto> UpdateProfile(UpdateProfileRequest request, CancellationToken ct) =>
        users.UpdateProfileAsync(User.GetUserId(), request, ct);

    [HttpPut("me/status")]
    public Task<CurrentUserDto> SetStatus(SetStatusRequest request, CancellationToken ct) =>
        users.SetStatusAsync(User.GetUserId(), request, ct);

    [HttpPut("me/avatar-color")]
    public Task<CurrentUserDto> SetAvatarColor(SetAvatarColorRequest request, CancellationToken ct) =>
        users.SetAvatarColorAsync(User.GetUserId(), request, ct);

    [HttpPut("me/avatar")]
    [TypeFilter<UploadSizeLimitFilter>]
    public async Task<CurrentUserDto> SetAvatar(IFormFile file, [FromForm] AvatarCrop crop, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        return await users.SetAvatarAsync(User.GetUserId(), content, crop, ct);
    }

    [HttpDelete("me/avatar")]
    public Task<CurrentUserDto> RemoveAvatar(CancellationToken ct) => users.RemoveAvatarAsync(User.GetUserId(), ct);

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
