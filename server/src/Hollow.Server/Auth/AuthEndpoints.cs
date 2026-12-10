using Hollow.Server.Api;
using Hollow.Server.Data;
using Hollow.Server.Data.Entities;
using Hollow.Server.Invites;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Auth;

public sealed record RegisterRequest(string? Username, string? DisplayName, string? Password, string? InviteCode);

public sealed record LoginRequest(string? Username, string? Password);

public sealed record RefreshRequest(string? RefreshToken);

public static class AuthEndpoints
{
    public const string RateLimitPolicy = "auth";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").RequireRateLimiting(RateLimitPolicy);
        group.MapPost("/register", RegisterAsync);
        group.MapPost("/login", LoginAsync);
        group.MapPost("/refresh", RefreshAsync);
        group.MapPost("/logout", LogoutAsync);
        return app;
    }

    private static async Task<Results<Ok<AuthResponse>, ValidationProblem>> RegisterAsync(
        RegisterRequest request, HollowDbContext db, IPasswordHasher<User> hasher, TokenService tokens, CancellationToken ct)
    {
        var username = AccountRules.NormalizeUsername(request.Username);
        var displayName = (request.DisplayName ?? "").Trim();
        var errors = AccountRules.Validate(username, displayName, request.Password);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var code = InviteCodes.Normalize(request.InviteCode);
        var now = DateTimeOffset.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var invite = await db.Invites.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Code == code && i.UsedAt == null && (i.ExpiresAt == null || i.ExpiresAt > now), ct);
        if (invite is null)
        {
            return InvalidInvite();
        }

        var user = new User
        {
            Username = username,
            DisplayName = displayName,
            PasswordHash = "",
            IsAdmin = invite.GrantsAdmin,
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return UsernameTaken();
        }

        // Claim the invite only if nobody else did in the meantime: each invite works once.
        var claimed = await db.Invites
            .Where(i => i.Id == invite.Id && i.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedAt, now).SetProperty(i => i.UsedByUserId, user.Id), ct);
        if (claimed == 0)
        {
            return InvalidInvite();
        }

        await transaction.CommitAsync(ct);
        return TypedResults.Ok(await tokens.IssueAsync(user, ct));
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request, HollowDbContext db, IPasswordHasher<User> hasher, TokenService tokens, CancellationToken ct)
    {
        var username = AccountRules.NormalizeUsername(request.Username);
        var password = request.Password ?? "";
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);

        if (user is null)
        {
            // Hash anyway, so the response time doesn't reveal whether the username exists.
            hasher.VerifyHashedPassword(DummyUser, DummyUser.PasswordHash, password);
            return InvalidLogin();
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
        {
            return InvalidLogin();
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = hasher.HashPassword(user, password);
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Ok(await tokens.IssueAsync(user, ct));
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> RefreshAsync(
        RefreshRequest request, TokenService tokens, CancellationToken ct)
    {
        var response = string.IsNullOrEmpty(request.RefreshToken) ? null : await tokens.RefreshAsync(request.RefreshToken, ct);
        return response is null
            ? TypedResults.Problem("The refresh token is invalid, expired or already used.", statusCode: StatusCodes.Status401Unauthorized)
            : TypedResults.Ok(response);
    }

    private static async Task<NoContent> LogoutAsync(RefreshRequest request, TokenService tokens, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(request.RefreshToken))
        {
            await tokens.RevokeAsync(request.RefreshToken, ct);
        }

        return TypedResults.NoContent();
    }

    private static readonly User DummyUser = CreateDummyUser();

    private static User CreateDummyUser()
    {
        var user = new User { Username = "", DisplayName = "", PasswordHash = "" };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Guid.NewGuid().ToString());
        return user;
    }

    private static ValidationProblem InvalidInvite() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["inviteCode"] = ["This invite code is invalid, expired or already used."],
        });

    private static ValidationProblem UsernameTaken() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["username"] = ["This username is taken."],
        });

    private static ProblemHttpResult InvalidLogin() =>
        TypedResults.Problem("Wrong username or password.", statusCode: StatusCodes.Status401Unauthorized);
}
