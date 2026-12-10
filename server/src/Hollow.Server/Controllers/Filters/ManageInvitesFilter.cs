using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Services;
using Hollow.Server.Services.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Hollow.Server.Controllers.Filters;

/// <summary>
/// Lets only admins manage invites. Checked in the database, as access tokens don't say who is an admin.
/// </summary>
public sealed class ManageInvitesFilter(UserService users) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (!await users.IsAdminAsync(http.User.GetUserId(), http.RequestAborted))
        {
            throw new ForbiddenException("Only admins can manage invites.");
        }

        await next();
    }
}
