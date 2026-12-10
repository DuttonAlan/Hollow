using Hollow.Server.Auth;
using Hollow.Server.Data;
using Hollow.Server.Data.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Invites;

public sealed record CreateInviteRequest(int? ExpiresInHours);

public sealed record InviteDto(Guid Id, string Code, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);

/// <summary>
/// Admin-only: create, list and delete unused invites.
/// </summary>
public static class InviteEndpoints
{
    public const int DefaultExpiryHours = 7 * 24;
    public const int MaxExpiryHours = 30 * 24;

    public static IEndpointRouteBuilder MapInviteEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/invites").RequireAuthorization().AddEndpointFilter(RequireAdminAsync);
        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);
        return app;
    }

    private static async Task<Ok<List<InviteDto>>> ListAsync(HollowDbContext db, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var invites = await db.Invites.AsNoTracking()
            .Where(i => i.UsedAt == null && (i.ExpiresAt == null || i.ExpiresAt > now))
            .OrderByDescending(i => i.Id)
            .Select(i => new InviteDto(i.Id, i.Code, i.CreatedAt, i.ExpiresAt))
            .ToListAsync(ct);
        return TypedResults.Ok(invites);
    }

    private static async Task<Results<Created<InviteDto>, ValidationProblem>> CreateAsync(
        CreateInviteRequest request, HttpContext http, HollowDbContext db, CancellationToken ct)
    {
        var hours = request.ExpiresInHours ?? DefaultExpiryHours;
        if (hours is < 1 or > MaxExpiryHours)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["expiresInHours"] = [$"Use 1–{MaxExpiryHours} hours."],
            });
        }

        var now = DateTimeOffset.UtcNow;
        var invite = new Invite
        {
            Code = InviteCodes.New(),
            CreatedByUserId = http.User.GetUserId(),
            CreatedAt = now,
            ExpiresAt = now.AddHours(hours),
        };
        db.Invites.Add(invite);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/invites/{invite.Id}", new InviteDto(invite.Id, invite.Code, invite.CreatedAt, invite.ExpiresAt));
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(Guid id, HollowDbContext db, CancellationToken ct)
    {
        var deleted = await db.Invites.Where(i => i.Id == id && i.UsedAt == null).ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async ValueTask<object?> RequireAdminAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var db = http.RequestServices.GetRequiredService<HollowDbContext>();
        var userId = http.User.GetUserId();
        var isAdmin = await db.Users.AnyAsync(u => u.Id == userId && u.IsAdmin, http.RequestAborted);
        return isAdmin
            ? await next(context)
            : TypedResults.Problem("Only admins can manage invites.", statusCode: StatusCodes.Status403Forbidden);
    }
}
