using System.Net.Http.Headers;
using System.Net.Http.Json;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.LiveKit;
using Hollow.Server.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Hollow.Server.Tests;

/// <summary>
/// Runs the server in-memory against a real Postgres. One container is shared by the whole test run
/// (started on first use, removed by Testcontainers when the run ends); every factory gets its own database.
/// </summary>
public sealed class HollowFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly Lazy<Task<PostgreSqlContainer>> Container = new(StartContainerAsync);

    /// <summary>
    /// The upload limit tests run with.
    /// </summary>
    public const int MaxFileBytes = 1024 * 1024;

    /// <summary>
    /// How long users still count as online after disconnecting.
    /// </summary>
    public const int OfflineDelaySeconds = 1;

    /// <summary>
    /// Stands in for LiveKit's API.
    /// </summary>
    public FakeLiveKit LiveKit { get; } = new();

    private readonly string _storagePath = Path.Combine(Path.GetTempPath(), $"hollow-test-{Guid.NewGuid():N}");
    private string _connectionString = "";
    private int _userCounter;

    public async Task InitializeAsync()
    {
        var container = await Container.Value;
        _connectionString = new NpgsqlConnectionStringBuilder(container.GetConnectionString())
        {
            Database = $"hollow_test_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        if (Directory.Exists(_storagePath))
        {
            Directory.Delete(_storagePath, recursive: true);
        }
    }

    /// <summary>
    /// Every file in the server's storage folder.
    /// </summary>
    public string[] StoredFiles() => Directory.GetFiles(_storagePath, "*", SearchOption.AllDirectories);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Hollow", _connectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Auth:SigningKey", "hollow-test-signing-key-0123456789abcdef");
        builder.UseSetting("Auth:RateLimitPerMinute", "100000");
        builder.UseSetting("Gateway:OfflineDelaySeconds", $"{OfflineDelaySeconds}");
        builder.UseSetting("Attachments:Path", _storagePath);
        builder.UseSetting("Attachments:MaxFileBytes", $"{MaxFileBytes}");
        builder.UseSetting("LiveKit:Url", FakeLiveKit.Url);
        builder.UseSetting("LiveKit:ApiKey", FakeLiveKit.ApiKey);
        builder.UseSetting("LiveKit:ApiSecret", FakeLiveKit.ApiSecret);
        builder.ConfigureTestServices(services =>
            services.AddHttpClient<LiveKitClient>().ConfigurePrimaryHttpMessageHandler(() => LiveKit));
    }

    public async Task<T> WithDbAsync<T>(Func<HollowDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<HollowDbContext>());
    }

    /// <summary>
    /// Creates an invite directly in the database, bypassing the admin-only API.
    /// </summary>
    public Task<string> CreateInviteAsync(DateTimeOffset? expiresAt = null) => WithDbAsync(async db =>
    {
        var invite = new Invite { Code = InviteCodes.New(), ExpiresAt = expiresAt ?? DateTimeOffset.UtcNow.AddDays(1) };
        db.Invites.Add(invite);
        await db.SaveChangesAsync();
        return invite.Code;
    });

    /// <summary>
    /// Registers a new user and returns a client that sends their access token.
    /// </summary>
    public async Task<TestUser> CreateUserAsync(string? username = null)
    {
        username ??= $"user{Interlocked.Increment(ref _userCounter)}_{Guid.NewGuid().ToString("N")[..6]}";
        var code = await CreateInviteAsync();

        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/auth/register",
            new RegisterRequest(username, $"Display {username}", "correct horse battery", code));
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options))!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return new TestUser(auth, client);
    }

    private static async Task<PostgreSqlContainer> StartContainerAsync()
    {
        var container = new PostgreSqlBuilder("postgres:18-alpine").Build();
        await container.StartAsync();
        return container;
    }
}

public sealed record TestUser(AuthResponse Auth, HttpClient Client) : IDisposable
{
    public Guid Id => Auth.User.Id;

    public void Dispose() => Client.Dispose();
}
