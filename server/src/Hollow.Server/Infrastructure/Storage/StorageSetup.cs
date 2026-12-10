namespace Hollow.Server.Infrastructure.Storage;

public static class StorageSetup
{
    public static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<AttachmentOptions>()
            .Bind(config.GetSection(AttachmentOptions.Section))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Path), "Attachments:Path must be set.")
            .Validate(o => o.MaxFileBytes > 0, "Attachments:MaxFileBytes must be positive.")
            .Validate(o => o.UnsentLifetimeHours > 0, "Attachments:UnsentLifetimeHours must be positive.")
            .ValidateOnStart();

        services.AddSingleton<IFileStore, LocalFileStore>();
        services.AddSingleton<ImageProcessor>();
        services.AddSingleton<DownloadLinks>();
        return services;
    }
}
