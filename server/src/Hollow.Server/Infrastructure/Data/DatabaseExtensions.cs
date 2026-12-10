using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Infrastructure.Data;

public static partial class DatabaseExtensions
{
    public static IServiceCollection AddHollowDatabase(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<DatabaseOptions>(config.GetSection(DatabaseOptions.Section));

        var connectionString = config.GetConnectionString("Hollow")
            ?? throw new InvalidOperationException("Connection string 'ConnectionStrings:Hollow' is not configured.");

        services.AddDbContext<HollowDbContext>(o => o
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        return services;
    }

    public static async Task MigrateDatabaseIfEnabledAsync(this WebApplication app)
    {
        var options = app.Configuration.GetSection(DatabaseOptions.Section).Get<DatabaseOptions>() ?? new();
        if (!options.MigrateOnStartup)
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HollowDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<HollowDbContext>>();

        LogMigrating(logger);
        await db.Database.MigrateAsync();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying database migrations")]
    private static partial void LogMigrating(ILogger logger);
}
