using Microsoft.Extensions.Options;

namespace Hollow.Server.Gateway;

public static class GatewayEndpoints
{
    public static IServiceCollection AddGateway(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<GatewayOptions>(config.GetSection(GatewayOptions.Section));
        services.AddSingleton<ConnectionRegistry>();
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

            // TODO(#13): authenticate the connection and use the user ID from the access token.
            // Until then every connection is an anonymous user of its own.
            var userId = Guid.CreateVersion7();

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await handler.RunAsync(socket, userId, context.RequestAborted);
            return Results.Empty;
        });

        return app;
    }
}
