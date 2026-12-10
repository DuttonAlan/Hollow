using Hollow.Server.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services.Background;

/// <summary>
/// Deletes uploads that were never sent, once an hour.
/// </summary>
public sealed partial class UnsentAttachmentsJob(
    IServiceScopeFactory scopes, IOptions<AttachmentOptions> options, ILogger<UnsentAttachmentsJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AttachmentCleaner>()
                    .DeleteUnsentAsync(DateTimeOffset.UtcNow.AddHours(-options.Value.UnsentLifetimeHours), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // E.g. the database is down; the next run tries again.
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete unsent attachments")]
    private static partial void LogFailed(ILogger logger, Exception ex);
}
