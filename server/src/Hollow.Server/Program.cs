using Hollow.Server.Data;
using Hollow.Server.Gateway;
using Hollow.Server.Health;

var builder = WebApplication.CreateBuilder(args);

// Configuration: appsettings.json → appsettings.{Environment}.json → environment variables
// (e.g. ConnectionStrings__Hollow, Gateway__HeartbeatIntervalSeconds). Built into WebApplication.

builder.Services.AddHollowDatabase(builder.Configuration);
builder.Services.AddHollowHealthChecks();
builder.Services.AddGateway(builder.Configuration);

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

await app.MigrateDatabaseIfEnabledAsync();

app.UseCors();
app.MapHollowHealthChecks();
app.UseGateway();

await app.RunAsync();

/// <summary>Exposed for WebApplicationFactory in tests.</summary>
public partial class Program;
