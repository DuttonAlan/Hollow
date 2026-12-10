using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hollow.Server.Infrastructure.Data;

/// <summary>
/// Used by <c>dotnet ef</c> so creating migrations doesn't need the app's configuration or a running database.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<HollowDbContext>
{
    public HollowDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<HollowDbContext>()
            .UseNpgsql("Host=localhost;Database=hollow")
            .UseSnakeCaseNamingConvention()
            .Options);
}
