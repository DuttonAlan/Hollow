using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Hollow.Server.Infrastructure.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The signed-in user's ID from the access token's <c>sub</c> claim.
    /// </summary>
    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? throw new InvalidOperationException("The principal has no 'sub' claim."));
}
