using System.Data.Common;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services.Background;

/// <summary>
/// While the server has no users, logs an invite code at startup. The account registered with it becomes the first admin.
/// The same code is shown on every start until it is used.
/// </summary>
public sealed partial class BootstrapInvite(IServiceScopeFactory scopes, ILogger<BootstrapInvite> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HollowDbContext>();

            if (await db.Users.AnyAsync(cancellationToken))
            {
                return;
            }

            var invite = await db.Invites.FirstOrDefaultAsync(i => i.GrantsAdmin && i.UsedAt == null, cancellationToken);
            if (invite is null)
            {
                invite = new Invite { Code = InviteCodes.New(), GrantsAdmin = true };
                db.Invites.Add(invite);
                await db.SaveChangesAsync(cancellationToken);
            }

            LogBootstrapInvite(logger, invite.Code);
        }
        catch (DbException ex)
        {
            LogBootstrapFailed(logger, ex);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "No accounts yet. Register the first (admin) account with invite code {InviteCode}")]
    private static partial void LogBootstrapInvite(ILogger logger, string inviteCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not check for or create the bootstrap invite")]
    private static partial void LogBootstrapFailed(ILogger logger, Exception ex);
}
