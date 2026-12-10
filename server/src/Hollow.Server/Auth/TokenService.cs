using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Hollow.Server.Data;
using Hollow.Server.Data.Entities;
using Hollow.Server.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hollow.Server.Auth;

/// <summary>
/// Issues access and refresh tokens for a user, independent of how the user signed in.
/// Access tokens are short-lived HS256 JWTs; refresh tokens are random, stored hashed, and rotate on every use.
/// </summary>
public sealed class TokenService(HollowDbContext db, IOptions<AuthOptions> options)
{
    private static readonly JsonWebTokenHandler Handler = new();

    private AuthOptions Options => options.Value;

    /// <summary>
    /// Starts a new session (refresh token family) for the user.
    /// </summary>
    public Task<AuthResponse> IssueAsync(User user, CancellationToken ct) => IssueAsync(user, Ids.New(), ct);

    /// <summary>
    /// Exchanges a refresh token for a new pair. Returns null if the token is unknown, expired or revoked.
    /// A revoked token being used again means it was copied, so the whole family is revoked.
    /// </summary>
    public async Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = Hash(refreshToken);
        var token = await db.RefreshTokens.AsNoTracking().Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        if (token.RevokedAt is not null)
        {
            await RevokeFamilyAsync(token.FamilyId, ct);
            return null;
        }

        if (token.ExpiresAt <= now)
        {
            return null;
        }

        // Conditional update, so two concurrent refreshes with the same token can't both succeed.
        var revoked = await db.RefreshTokens
            .Where(t => t.Id == token.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        if (revoked == 0)
        {
            await RevokeFamilyAsync(token.FamilyId, ct);
            return null;
        }

        return await IssueAsync(token.User, token.FamilyId, ct);
    }

    /// <summary>
    /// Ends the session the refresh token belongs to. Unknown tokens are ignored.
    /// </summary>
    public async Task RevokeAsync(string refreshToken, CancellationToken ct)
    {
        var hash = Hash(refreshToken);
        var familyId = await db.RefreshTokens.Where(t => t.TokenHash == hash).Select(t => (Guid?)t.FamilyId).FirstOrDefaultAsync(ct);
        if (familyId is { } id)
        {
            await RevokeFamilyAsync(id, ct);
        }
    }

    /// <summary>
    /// Signing key and validation parameters shared by issuing and the JwtBearer handler.
    /// </summary>
    public static TokenValidationParameters ValidationParameters(AuthOptions options) => new()
    {
        ValidIssuer = options.Issuer,
        ValidAudience = options.Issuer,
        IssuerSigningKey = SigningKey(options),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = JwtRegisteredClaimNames.UniqueName,
        ClockSkew = TimeSpan.FromSeconds(30),
    };

    private async Task<AuthResponse> IssueAsync(User user, Guid familyId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var accessExpires = now.AddMinutes(Options.AccessTokenMinutes);
        var accessToken = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Options.Issuer,
            Audience = Options.Issuer,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = accessExpires.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.UniqueName, user.Username),
            ]),
            SigningCredentials = new SigningCredentials(SigningKey(Options), SecurityAlgorithms.HmacSha256),
        });

        var refreshToken = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var refreshExpires = now.AddDays(Options.RefreshTokenDays);
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = Hash(refreshToken),
            CreatedAt = now,
            ExpiresAt = refreshExpires,
        });
        await db.SaveChangesAsync(ct);

        return new AuthResponse(accessToken, accessExpires, refreshToken, refreshExpires, CurrentUserDto.From(user));
    }

    private async Task RevokeFamilyAsync(Guid familyId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    private static SymmetricSecurityKey SigningKey(AuthOptions options) => new(Encoding.UTF8.GetBytes(options.SigningKey));

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
