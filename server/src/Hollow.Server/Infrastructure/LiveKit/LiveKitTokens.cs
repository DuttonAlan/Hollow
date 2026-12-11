using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hollow.Server.Infrastructure.LiveKit;

/// <summary>
/// Signs and checks LiveKit's tokens: HS256 JWTs issued by the API key and signed with the API secret.
/// </summary>
public sealed class LiveKitTokens(IOptions<LiveKitOptions> options)
{
    /// <summary>
    /// Only covers connecting: LiveKit sends connected clients fresh tokens for reconnects.
    /// </summary>
    private static readonly TimeSpan JoinLifetime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ApiLifetime = TimeSpan.FromMinutes(1);

    private static readonly JsonWebTokenHandler Handler = new();

    /// <summary>
    /// Lets the user join the room, receive everyone and send their microphone and their screen with its audio.
    /// </summary>
    public string CreateJoinToken(string room, string identity, string name) => Create(
        JoinLifetime,
        new Dictionary<string, object>
        {
            ["room"] = room,
            ["roomJoin"] = true,
            ["canSubscribe"] = true,
            ["canPublish"] = true,
            ["canPublishSources"] = new List<object> { "microphone", "screen_share", "screen_share_audio" },
            ["canPublishData"] = false,
        },
        new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = identity, [JwtRegisteredClaimNames.Name] = name });

    /// <summary>
    /// For this server's own API calls. LiveKit accepts the room permissions only for the room named.
    /// </summary>
    public string CreateApiToken(string? room = null) => Create(
        ApiLifetime,
        room is null
            ? new Dictionary<string, object> { ["roomList"] = true }
            : new Dictionary<string, object> { ["roomAdmin"] = true, ["room"] = room });

    /// <summary>
    /// Whether LiveKit sent this webhook: the token is signed with the API secret and carries the body's hash.
    /// Join tokens are signed with the same secret but have no hash, so they don't pass.
    /// </summary>
    public async Task<bool> IsWebhookAuthenticAsync(string? token, ReadOnlyMemory<byte> body)
    {
        if (string.IsNullOrEmpty(token))
        {
            return false;
        }

        var result = await Handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = options.Value.ApiKey,
            ValidateAudience = false,
            IssuerSigningKey = SigningKey(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
        });
        if (!result.IsValid || !result.Claims.TryGetValue("sha256", out var claim) || claim is not string hash)
        {
            return false;
        }

        var expected = Convert.ToBase64String(SHA256.HashData(body.Span));
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(hash), Encoding.UTF8.GetBytes(expected));
    }

    private string Create(TimeSpan lifetime, Dictionary<string, object> grants, Dictionary<string, object>? claims = null)
    {
        var now = DateTime.UtcNow;
        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Value.ApiKey,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + lifetime,
            Claims = new Dictionary<string, object>(claims ?? []) { ["video"] = grants },
            SigningCredentials = new SigningCredentials(SigningKey(), SecurityAlgorithms.HmacSha256),
        });
    }

    /// <summary>
    /// The library refuses keys under 32 bytes, such as the secret of LiveKit's dev mode. HMAC itself fills short
    /// keys up with zeros, so doing that here gives the same signature.
    /// </summary>
    private SymmetricSecurityKey SigningKey()
    {
        var key = Encoding.UTF8.GetBytes(options.Value.ApiSecret);
        if (key.Length < 32)
        {
            Array.Resize(ref key, 32);
        }

        return new SymmetricSecurityKey(key);
    }
}
