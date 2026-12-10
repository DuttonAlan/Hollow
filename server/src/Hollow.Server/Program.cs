using Hollow.Server.Api;
using Hollow.Server.Attachments;
using Hollow.Server.Auth;
using Hollow.Server.Conversations;
using Hollow.Server.Data;
using Hollow.Server.Gateway;
using Hollow.Server.Health;
using Hollow.Server.Invites;
using Hollow.Server.Users;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHollowDatabase(builder.Configuration);
builder.Services.AddHollowHealthChecks();
builder.Services.AddGateway(builder.Configuration);
builder.Services.AddHollowAuth(builder.Configuration);
builder.Services.AddAttachments(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o => HollowJson.Configure(o.SerializerOptions));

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
app.MapAuthEndpoints();
app.MapInviteEndpoints();
app.MapUserEndpoints();
app.MapConversationEndpoints();
app.MapGroupEndpoints();
app.MapMessageEndpoints();
app.MapAttachmentEndpoints();

await app.RunAsync();

/// <summary>
/// Exposed for WebApplicationFactory in tests.
/// </summary>
public partial class Program;
