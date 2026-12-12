using System.Security.Cryptography;
using System.Text.Encodings.Web;

namespace Hollow.Server.Controllers.Pages;

/// <summary>
/// The web page an invite link opens: it offers to open Hollow with the invite and to download Hollow.
/// The HTML is <c>InvitePage.html</c>, embedded in the assembly.
/// </summary>
public static class InvitePage
{
    private static readonly string Template = LoadTemplate();

    public static IServiceCollection AddInvitePage(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<InvitePageOptions>()
            .Bind(config.GetSection(InvitePageOptions.Section))
            .Validate(
                o => o.DownloadUrl is { IsAbsoluteUri: true } url && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp),
                "Invites:DownloadUrl must be an http:// or https:// address.")
            .ValidateOnStart();
        return services;
    }

    /// <summary>
    /// The page for a well-formed invite code, and the nonce its script runs with.
    /// </summary>
    public static (string Html, string Nonce) Render(string code, Uri downloadUrl)
    {
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        var html = Template
            .Replace("{{code}}", HtmlEncoder.Default.Encode(code), StringComparison.Ordinal)
            .Replace("{{downloadUrl}}", HtmlEncoder.Default.Encode(downloadUrl.AbsoluteUri), StringComparison.Ordinal)
            .Replace("{{nonce}}", nonce, StringComparison.Ordinal);
        return (html, nonce);
    }

    private static string LoadTemplate()
    {
        using var stream = typeof(InvitePage).Assembly.GetManifestResourceStream($"{typeof(InvitePage).FullName}.html")
            ?? throw new InvalidOperationException("InvitePage.html is not embedded in the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
