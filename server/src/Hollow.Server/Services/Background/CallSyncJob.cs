using Hollow.Server.Infrastructure.LiveKit;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services.Background;

/// <summary>
/// Compares the running calls with LiveKit's rooms at startup and then regularly.
/// </summary>
public sealed partial class CallSyncJob(
    IServiceScopeFactory scopes, IOptions<LiveKitOptions> options, ILogger<CallSyncJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var failing = false;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.SyncIntervalSeconds));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<CallService>().SyncAsync(stoppingToken);
                failing = false;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // E.g. LiveKit is down; the next run tries again. Logged once, not on every run.
                if (!failing)
                {
                    LogFailed(logger, ex);
                }

                failing = true;
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not compare calls with LiveKit; calls may be missing until it answers")]
    private static partial void LogFailed(ILogger logger, Exception ex);
}
