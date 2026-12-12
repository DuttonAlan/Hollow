namespace Hollow.Server.Controllers.Pages;

public sealed class InvitePageOptions
{
    public const string Section = "Invites";

    /// <summary>
    /// Where the invite page sends people who don't have Hollow yet.
    /// </summary>
    public Uri DownloadUrl { get; set; } = new("https://github.com/DuttonAlan/Hollow/releases/latest");
}
