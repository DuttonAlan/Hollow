using Hollow.Server.Contracts;
using Hollow.Server.Controllers.Filters;
using Hollow.Server.Controllers.Pages;
using Hollow.Server.Infrastructure.Auth;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.Health;
using Hollow.Server.Infrastructure.LiveKit;
using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHollowDatabase(builder.Configuration);
builder.Services.AddHollowHealthChecks();
builder.Services.AddGateway(builder.Configuration);
builder.Services.AddHollowAuth(builder.Configuration);
builder.Services.AddFileStorage(builder.Configuration);
builder.Services.AddLiveKit(builder.Configuration);
builder.Services.AddHollowServices();
builder.Services.AddInvitePage(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddControllers(o => o.Filters.Add<ServiceExceptionFilter>())
    .AddJsonOptions(o =>
    {
        HollowJson.Configure(o.JsonSerializerOptions);
        // Parser messages name .NET types.
        o.AllowInputFormatterExceptionMessages = false;
    });

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

await app.MigrateDatabaseIfEnabledAsync();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHollowHealthChecks();
app.UseGateway();
app.MapControllers();

await app.RunAsync();

/// <summary>
/// Exposed for WebApplicationFactory in tests.
/// </summary>
public partial class Program;
