using Microsoft.Extensions.Options;

namespace Hollow.Server.Infrastructure.LiveKit;

public static class LiveKitSetup
{
    public static IServiceCollection AddLiveKit(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<LiveKitOptions>()
            .Bind(config.GetSection(LiveKitOptions.Section))
            .Validate(o => o.HasValidUrl, "LiveKit:Url must be the ws:// or wss:// address clients reach LiveKit at.")
            .Validate(o => o.HasValidApiUrl, "LiveKit:ApiUrl must be an http:// or https:// address, or empty.")
            .Validate(o => o.ApiKey.Length > 0 && o.ApiSecret.Length > 0, "LiveKit:ApiKey and LiveKit:ApiSecret must be set.")
            .Validate(o => o.SyncIntervalSeconds > 0, "LiveKit:SyncIntervalSeconds must be positive.")
            .ValidateOnStart();

        services.AddSingleton<LiveKitTokens>();
        services.AddSingleton<CallRegistry>();
        services.AddHttpClient<LiveKitClient>((provider, http) =>
        {
            http.BaseAddress = provider.GetRequiredService<IOptions<LiveKitOptions>>().Value.ApiBaseAddress;
            http.Timeout = TimeSpan.FromSeconds(5);
        });
        return services;
    }
}
