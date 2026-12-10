using Hollow.Server.Infrastructure.Data;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace Hollow.Server.Infrastructure.Health;

public static class HealthSetup
{
    private const string ReadyTag = "ready";

    public static IServiceCollection AddHollowHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddDbContextCheck<HollowDbContext>("database", tags: [ReadyTag]);
        return services;
    }

    public static WebApplication MapHollowHealthChecks(this WebApplication app)
    {
        // Liveness: the process is up. No dependencies checked, so it stays cheap.
        app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });

        // Readiness: dependencies (database) are reachable.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains(ReadyTag) });

        return app;
    }
}
