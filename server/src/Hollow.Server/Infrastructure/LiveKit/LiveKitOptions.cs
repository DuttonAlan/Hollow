namespace Hollow.Server.Infrastructure.LiveKit;

public sealed class LiveKitOptions
{
    public const string Section = "LiveKit";

    /// <summary>
    /// The address clients connect to, <c>ws://</c> or <c>wss://</c>.
    /// </summary>
    public string Url { get; set; } = "";

    /// <summary>
    /// The address this server reaches LiveKit's API at, <c>http://</c> or <c>https://</c>. Empty if it is the
    /// same as <see cref="Url"/>.
    /// </summary>
    public string ApiUrl { get; set; } = "";

    public string ApiKey { get; set; } = "";

    public string ApiSecret { get; set; } = "";

    /// <summary>
    /// How often running calls are compared with LiveKit's rooms.
    /// </summary>
    public int SyncIntervalSeconds { get; set; } = 60;

    internal bool HasValidUrl => IsUrl(Url, "ws", "wss");

    internal bool HasValidApiUrl => ApiUrl.Length == 0 || IsUrl(ApiUrl, "http", "https");

    internal Uri ApiBaseAddress
    {
        get
        {
            var builder = new UriBuilder(ApiUrl.Length > 0 ? ApiUrl : Url);
            var port = builder.Uri.IsDefaultPort ? -1 : builder.Port;
            builder.Scheme = builder.Scheme switch { "ws" => "http", "wss" => "https", var scheme => scheme };
            builder.Port = port;
            builder.Path = builder.Path.TrimEnd('/') + "/";
            return builder.Uri;
        }
    }

    private static bool IsUrl(string value, params string[] schemes) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && schemes.Contains(uri.Scheme);
}
