namespace Hollow.Server.Infrastructure.Data;

public sealed class DatabaseOptions
{
    public const string Section = "Database";

    /// <summary>
    /// Apply pending EF Core migrations when the server starts. Enabled in Development.
    /// </summary>
    public bool MigrateOnStartup { get; set; }
}
