using System.Text;

namespace Hollow.Server.Infrastructure.Auth;

public sealed class AuthOptions
{
    public const string Section = "Auth";

    /// <summary>
    /// HMAC key that signs access tokens, at least 32 bytes. Generate one with <c>openssl rand -base64 48</c>.
    /// </summary>
    public string SigningKey { get; set; } = "";

    public string Issuer { get; set; } = "hollow";

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>
    /// Requests per minute and client IP to the /auth endpoints.
    /// </summary>
    public int RateLimitPerMinute { get; set; } = 30;

    internal bool HasValidSigningKey => Encoding.UTF8.GetByteCount(SigningKey) >= 32;
}
