using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hollow.Server.Controllers;

[ApiController]
[Authorize]
public sealed class SearchController(SearchService search) : ControllerBase
{
    [HttpGet("search/messages")]
    public Task<SearchResults> Messages(
        [FromQuery(Name = "q")] string? query, Guid? conversationId, Guid? before, int? limit, CancellationToken ct) =>
        search.SearchAsync(User.GetUserId(), query, conversationId, before, limit, ct);
}
