using Hollow.Server.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Infrastructure.Gateway;

public static class GatewaySetup
{
    public static IServiceCollection AddGateway(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<GatewayOptions>(config.GetSection(GatewayOptions.Section));
        services.AddSingleton<ConnectionRegistry>();
        services.AddSingleton<PresenceTracker>();
        services.AddHostedService(s => s.GetRequiredService<PresenceTracker>());
        services.AddSingleton<TypingRelay>();
        services.AddSingleton<SoundboardRelay>();
        services.AddSingleton<GatewayHandler>();
        return services;
    }

    public static WebApplication UseGateway(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<GatewayOptions>>().Value;
        app.UseWebSockets(new WebSocketOptions
        {
            KeepAliveInterval = TimeSpan.FromSeconds(options.KeepAliveIntervalSeconds),
            KeepAliveTimeout = TimeSpan.FromSeconds(options.KeepAliveTimeoutSeconds),
        });

        app.Map("/ws", async (HttpContext context, GatewayHandler handler) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                return Results.BadRequest("Expected a WebSocket upgrade request.");
            }

            // Authenticated by the access token in the access_token query parameter (see AuthSetup),
            // because browsers can't set headers on WebSocket requests. Checked once, when connecting.
            var userId = context.User.GetUserId();

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await handler.RunAsync(socket, userId, context.RequestAborted);
            return Results.Empty;
        }).RequireAuthorization();

        return app;
    }
}
