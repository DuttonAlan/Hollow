using Hollow.Server.Auth;
using Hollow.Server.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Users;

public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/users").RequireAuthorization();
        group.MapGet("/me", GetMeAsync);
        group.MapGet("/", SearchAsync);
        return app;
    }

    private static async Task<Results<Ok<CurrentUserDto>, NotFound>> GetMeAsync(
        HttpContext http, HollowDbContext db, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        return user is null ? TypedResults.NotFound() : TypedResults.Ok(CurrentUserDto.From(user));
    }

    /// <summary>
    /// Users whose username contains <paramref name="search"/>, prefix matches first. Never includes the caller.
    /// </summary>
    private static async Task<Ok<List<UserDto>>> SearchAsync(
        HttpContext http, HollowDbContext db, string? search, int? limit, CancellationToken ct)
    {
        var query = AccountRules.NormalizeUsername(search);
        if (query.Length == 0)
        {
            return TypedResults.Ok(new List<UserDto>());
        }

        var userId = http.User.GetUserId();
        var users = await db.Users.AsNoTracking()
            .Where(u => u.Id != userId && u.Username.Contains(query))
            .OrderBy(u => u.Username.StartsWith(query) ? 0 : 1)
            .ThenBy(u => u.Username)
            .Take(Math.Clamp(limit ?? 20, 1, 50))
            .Select(u => new UserDto(u.Id, u.Username, u.DisplayName))
            .ToListAsync(ct);
        return TypedResults.Ok(users);
    }
}
