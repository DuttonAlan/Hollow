using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hollow.Server.Services;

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
    public Task<AuthResponse> IssueAsync(User user, CancellationToken ct) => IssueAsync(user, Ids.New(), previousId: null, ct);

    /// <summary>
    /// Exchanges a refresh token for a new pair. Returns null if the token is unknown, expired or revoked.
    /// A used token works again for a short while if its successor is unused, as the client may never have received
    /// that one. Otherwise, using it again means it was copied, so the whole family is revoked.
    /// </summary>
    public async Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        // One transaction, so a client that hangs up halfway isn't left with a used token and no successor.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var response = await RefreshLockedAsync(Hash(refreshToken), ct);
        await transaction.CommitAsync(ct);
        return response;
    }

    private async Task<AuthResponse?> RefreshLockedAsync(byte[] hash, CancellationToken ct)
    {
        // The lock makes simultaneous requests with the same token take turns.
        var rows = await db.RefreshTokens
            .FromSql($"SELECT * FROM refresh_tokens WHERE token_hash = {hash} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(ct);
        if (rows.SingleOrDefault() is not { } token)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        if (token.RevokedAt is { } revokedAt)
        {
            var mayRetry = revokedAt.AddSeconds(Options.RefreshRetrySeconds) > now;
            if (!mayRetry || !await RevokeUnusedSuccessorAsync(token.Id, now, ct))
            {
                await RevokeFamilyAsync(token.FamilyId, ct);
                return null;
            }
        }
        else if (token.ExpiresAt <= now)
        {
            return null;
        }
        else
        {
            await db.RefreshTokens
                .Where(t => t.Id == token.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        }

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == token.UserId, ct);
        return await IssueAsync(user, token.FamilyId, token.Id, ct);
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
    /// Ends all of the user's sessions. Access tokens they were given keep working until they expire.
    /// </summary>
    public async Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    private async Task<AuthResponse> IssueAsync(User user, Guid familyId, Guid? previousId, CancellationToken ct)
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
            SigningCredentials = new SigningCredentials(JwtParameters.SigningKey(Options), SecurityAlgorithms.HmacSha256),
        });

        var refreshToken = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var refreshExpires = now.AddDays(Options.RefreshTokenDays);
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            FamilyId = familyId,
            PreviousId = previousId,
            TokenHash = Hash(refreshToken),
            CreatedAt = now,
            ExpiresAt = refreshExpires,
        });
        await db.SaveChangesAsync(ct);

        return new AuthResponse(accessToken, accessExpires, refreshToken, refreshExpires, CurrentUserDto.From(user));
    }

    /// <summary>
    /// Returns false if the successor was used, replaced or revoked already.
    /// </summary>
    private async Task<bool> RevokeUnusedSuccessorAsync(Guid tokenId, DateTimeOffset now, CancellationToken ct) =>
        await db.RefreshTokens
            .Where(t => t.PreviousId == tokenId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct) > 0;

    private async Task RevokeFamilyAsync(Guid familyId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
