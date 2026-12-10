using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Hollow.Server.Tests;

/// <summary>Runs the server in-memory without touching a real database.</summary>
public sealed class HollowFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Hollow", "Host=localhost;Database=hollow_test_unused");
        builder.UseSetting("Database:MigrateOnStartup", "false");
    }
}
