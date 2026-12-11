namespace Hollow.Server.Services.Background;

/// <summary>
/// Clears custom statuses whose time is up, every 30 seconds.
/// </summary>
public sealed partial class StatusExpiryJob(IServiceScopeFactory scopes, ILogger<StatusExpiryJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<UserService>().ClearExpiredStatusesAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // E.g. the database is down; the next run tries again.
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not clear expired statuses")]
    private static partial void LogFailed(ILogger logger, Exception ex);
}
