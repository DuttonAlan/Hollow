using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Registering with an invite, signing in, changing the password, and keeping or ending a session.
/// </summary>
public sealed class AuthService(
    HollowDbContext db, IPasswordHasher<User> hasher, TokenService tokens, ConnectionRegistry gateway)
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var username = AccountRules.NormalizeUsername(request.Username);
        var displayName = (request.DisplayName ?? "").Trim();
        var errors = AccountRules.Validate(username, displayName, request.Password);
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        var code = InviteCodes.Normalize(request.InviteCode);
        var now = DateTimeOffset.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var invite = await db.Invites.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Code == code && i.UsedAt == null && (i.ExpiresAt == null || i.ExpiresAt > now), ct);
        if (invite is null)
        {
            throw InvalidInvite();
        }

        var user = new User
        {
            Username = username,
            DisplayName = displayName,
            PasswordHash = "",
            IsAdmin = invite.GrantsAdmin,
            AvatarColor = await db.LeastUsedAvatarColorAsync(AccountRules.AvatarColors, ct),
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw UsernameTaken();
        }

        // Claim the invite only if nobody else did in the meantime: each invite works once.
        var claimed = await db.Invites
            .Where(i => i.Id == invite.Id && i.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedAt, now).SetProperty(i => i.UsedByUserId, user.Id), ct);
        if (claimed == 0)
        {
            throw InvalidInvite();
        }

        await transaction.CommitAsync(ct);
        // Everyone else lists all users, so they learn about the new one. Not cancellable: the account exists now.
        await gateway.SendToOthersAsync(
            user.Id, GatewayEnvelope.Create(GatewayEvents.UserCreated, UserDto.From(user)), CancellationToken.None);
        return await tokens.IssueAsync(user, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var username = AccountRules.NormalizeUsername(request.Username);
        var password = request.Password ?? "";
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);

        if (user is null)
        {
            // Hash anyway, so the response time doesn't reveal whether the username exists.
            hasher.VerifyHashedPassword(DummyUser, DummyUser.PasswordHash, password);
            throw InvalidLogin();
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
        {
            throw InvalidLogin();
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = hasher.HashPassword(user, password);
            await db.SaveChangesAsync(ct);
        }

        return await tokens.IssueAsync(user, ct);
    }

    /// <summary>
    /// Sets a new password and ends all of the user's sessions. The caller gets a new one in their place.
    /// </summary>
    public async Task<AuthResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct)
    {
        if (AccountRules.PasswordError(request.NewPassword) is { } error)
        {
            throw new ValidationException("newPassword", error);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException();
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword ?? "") == PasswordVerificationResult.Failed)
        {
            // Not 401, which would tell the client its token is no longer valid.
            throw new ValidationException("currentPassword", "This isn't your current password.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        user.PasswordHash = hasher.HashPassword(user, request.NewPassword!);
        await db.SaveChangesAsync(ct);
        await tokens.RevokeAllAsync(userId, ct);
        var response = await tokens.IssueAsync(user, ct);
        await transaction.CommitAsync(ct);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        var response = string.IsNullOrEmpty(request.RefreshToken) ? null : await tokens.RefreshAsync(request.RefreshToken, ct);
        return response ?? throw new UnauthorizedException("The refresh token is invalid, expired or already used.");
    }

    public async Task LogoutAsync(RefreshRequest request, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(request.RefreshToken))
        {
            await tokens.RevokeAsync(request.RefreshToken, ct);
        }
    }

    private static readonly User DummyUser = CreateDummyUser();

    private static User CreateDummyUser()
    {
        var user = new User { Username = "", DisplayName = "", PasswordHash = "" };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Guid.NewGuid().ToString());
        return user;
    }

    private static ValidationException InvalidInvite() =>
        new("inviteCode", "This invite code is invalid, expired or already used.");

    private static ValidationException UsernameTaken() => new("username", "This username is taken.");

    private static UnauthorizedException InvalidLogin() => new("Wrong username or password.");
}
