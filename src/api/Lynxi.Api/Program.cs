// src/api/Lynxi.Api/Program.cs
// The API host. Order of a request: sign-in validation (Keycloak token), identity (which practice and role), authorisation,
// then the endpoint inside one database transaction. Endpoints are in Features/, one file per area.
//
// Two one-shot modes, run as the database owner by the "migrate" container and never by the serving API:
//   --migrate=true           apply migrations and install the job tables
//   --seed=always | empty    write the fictional demo practice (wiping every table first, or only into an empty database)
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Hangfire;
using Hangfire.PostgreSql;
using Lynxi.Api.Common;
using Lynxi.Api.Features;
using Lynxi.Api.Features.Clinic;
using Lynxi.Api.Features.Family;
using Lynxi.Api.Jobs;
using Lynxi.Infrastructure;
using Lynxi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

if (config.GetValue("migrate", false) || config["seed"] is not null)
{
    if (config.GetValue("migrate", false)) await InfrastructureServices.MigrateAsync(config);
    if (config["seed"] is { } seed)
    {
        if (seed is not ("always" or "empty")) throw new InvalidOperationException("--seed takes 'always' (wipe and rewrite the demo practice) or 'empty' (only into an empty database).");
        await InfrastructureServices.SeedDemoAsync(config, onlyIfEmpty: seed == "empty", TimeProvider.System);
    }
    return;
}

builder.Services.AddLynxiInfrastructure(config);
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter())); // enums travel as their names (ADR 0007)
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddScoped<CurrentUser>().AddScoped<PracticeClock>().AddScoped<AfterCommit>().AddScoped<Dashboard>();
builder.Services.AddScoped<ChildFiles>().AddScoped<Readers>().AddScoped<Notifier>();
builder.Services.AddTransient<AlertEvaluator>();

if (config.GetValue("Push:Expo:Enabled", false)) builder.Services.AddHttpClient<IPushSender, ExpoPushSender>(c => c.Timeout = TimeSpan.FromSeconds(5)); // a slow push must not hold the clinician's save
else builder.Services.AddSingleton<IPushSender, LogOnlyPushSender>();

// Live updates. With Redis configured, several API instances share one set of dashboard groups.
var signalR = builder.Services.AddSignalR();
if (config.GetConnectionString("Redis") is { Length: > 0 } redis) signalR.AddStackExchangeRedis(redis);

// Background jobs run inside this process (ADR 0003). The job tables are installed by the migrate step, not here.
var jobs = config.GetValue("Jobs:Enabled", false);
if (jobs)
{
    builder.Services.AddHangfire(h => h.UsePostgreSqlStorage(
        o => o.UseNpgsqlConnection(config.GetConnectionString("App")!),
        new PostgreSqlStorageOptions { PrepareSchemaIfNecessary = false, SchemaName = InfrastructureServices.JobSchema }));
    builder.Services.AddHangfireServer(o => o.WorkerCount = 2);
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Authority is the address users sign in at and the issuer written in tokens.
        // MetadataAddress, when set, is where the API itself reaches Keycloak (inside Docker the two differ).
        var auth = config.GetSection("Auth");
        options.Authority = auth["Authority"];
        options.Audience = auth["Audience"];
        if (auth["MetadataAddress"] is { Length: > 0 } metadata) options.MetadataAddress = metadata;
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment() && auth.GetValue("RequireHttps", true);
        options.MapInboundClaims = false;
        options.TokenValidationParameters.ValidIssuer = auth["Authority"];
        options.TokenValidationParameters.NameClaimType = "preferred_username";
        options.TokenValidationParameters.RoleClaimType = "roles";
        options.Events = new JwtBearerEvents
        {
            // A browser cannot set a header on a WebSocket, so the dashboard hub also accepts the token in the query string.
            OnMessageReceived = context =>
            {
                if (context.HttpContext.Request.Path.StartsWithSegments(DashboardHub.Path) && context.Request.Query["access_token"] is { Count: > 0 } token)
                    context.Token = token;
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization(o => o.AddLynxiPolicies());

// The dashboard runs in a browser at another address, so its origin has to be named. Nothing else may call from a browser. No cookies are involved: the token travels in a header.
var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

// An invitation code is short enough to read aloud, so guessing is slowed: five tries a minute per sign-in name.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(FamilyEndpoints.RedeemLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.Identity?.Name ?? "anonymous", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

app.UseCors();
app.UseAuthentication();
app.UseMiddleware<IdentityMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();
if (app.Environment.IsDevelopment()) app.MapOpenApi(); // the generated client is built from it; it is not served on a hosted demo

app.MapGet("/health", async (LynxiDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new HealthResponse("ok")) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
    .WithName("Health");

var api = app.MapGroup("/api").AddEndpointFilter<TransactionFilter>();
Me.Map(api);
ReadEndpoints.Map(api);
Actions.Map(api);
FamilyEndpoints.Map(api);
app.MapHub<DashboardHub>(DashboardHub.Path);

if (jobs)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<AlertEvaluator>(AlertEvaluator.JobId, job => job.RunAsync(CancellationToken.None), Cron.Hourly());

app.Run();

/// <summary>Body of GET /health.</summary>
public record HealthResponse(string Status);

/// <summary>Exposed so the test project can host the API in memory.</summary>
public partial class Program;
