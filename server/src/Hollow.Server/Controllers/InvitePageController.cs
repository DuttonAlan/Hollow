using Hollow.Server.Controllers.Pages;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Controllers;

/// <summary>
/// The page behind an invite link, for people without an account. It doesn't look the invite up: whether the code
/// still works shows when they register with it.
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class InvitePageController(IOptions<InvitePageOptions> options) : ControllerBase
{
    [HttpGet("/invite/{code}")]
    public IActionResult Show(string code)
    {
        code = InviteCodes.Normalize(code);
        if (!InviteCodes.IsWellFormed(code))
        {
            return NotFound();
        }

        var (html, nonce) = InvitePage.Render(code, options.Value.DownloadUrl);

        var headers = Response.Headers;
        headers.ContentSecurityPolicy =
            $"default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-{nonce}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        // The code is in the address: keep it from the download site and from search engines.
        headers["Referrer-Policy"] = "no-referrer";
        headers["X-Robots-Tag"] = "noindex";
        headers.CacheControl = "no-store";

        return Content(html, "text/html; charset=utf-8");
    }
}
