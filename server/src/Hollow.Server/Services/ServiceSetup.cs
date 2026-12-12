using Hollow.Server.Services.Background;

namespace Hollow.Server.Services;

public static class ServiceSetup
{
    public static IServiceCollection AddHollowServices(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<TokenService>();
        services.AddScoped<InviteService>();
        services.AddScoped<UserService>();
        services.AddScoped<AvatarService>();
        services.AddScoped<ConversationService>();
        services.AddScoped<GroupService>();
        services.AddScoped<MessageService>();
        services.AddScoped<ReactionService>();
        services.AddScoped<GalleryService>();
        services.AddScoped<PinService>();
        services.AddScoped<SearchService>();
        services.AddScoped<AttachmentService>();
        services.AddScoped<AttachmentCleaner>();
        services.AddScoped<CallService>();
        services.AddScoped<CustomEmojiService>();
        services.AddScoped<SoundService>();

        services.AddHostedService<BootstrapInvite>();
        services.AddHostedService<UnsentAttachmentsJob>();
        services.AddHostedService<CallSyncJob>();
        services.AddHostedService<StatusExpiryJob>();
        return services;
    }
}
