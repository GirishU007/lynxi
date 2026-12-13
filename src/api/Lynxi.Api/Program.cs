// src/api/Lynxi.Api/Program.cs
// Phase 1 host: configuration, sign-in validation against Keycloak, the database, a health check and "who am I".
// Feature endpoints arrive in Phase 2.
using System.Security.Claims;
using Lynxi.Infrastructure;
using Lynxi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLynxiInfrastructure(builder.Configuration);
builder.Services.AddOpenApi();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Authority is the address users sign in at and the issuer written in tokens.
        // MetadataAddress, when set, is where the API itself reaches Keycloak (inside Docker the two differ).
        var auth = builder.Configuration.GetSection("Auth");
        options.Authority = auth["Authority"];
        options.Audience = auth["Audience"];
        if (auth["MetadataAddress"] is { Length: > 0 } metadata) options.MetadataAddress = metadata;
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment() && auth.GetValue("RequireHttps", true);
        options.MapInboundClaims = false;
        options.TokenValidationParameters.ValidIssuer = auth["Authority"];
        options.TokenValidationParameters.NameClaimType = "preferred_username";
        options.TokenValidationParameters.RoleClaimType = "roles";
    });
builder.Services.AddAuthorization();

// "dotnet Lynxi.Api.dll --migrate=true" applies migrations as the owner role and exits. The serving API never holds the owner's connection string.
if (builder.Configuration.GetValue("migrate", false))
{
    await InfrastructureServices.MigrateAsync(builder.Configuration);
    return;
}

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment()) app.MapOpenApi(); // the generated client is built from it; it is not served on a hosted demo

app.MapGet("/health", async (LynxiDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new HealthResponse("ok")) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
    .WithName("Health");

app.MapGet("/api/me", (ClaimsPrincipal user) =>
        Results.Ok(new MeResponse(user.Identity?.Name ?? "", user.FindAll("roles").Select(c => c.Value).Order().ToArray())))
    .RequireAuthorization()
    .WithName("Me");

app.Run();

/// <summary>Body of GET /health.</summary>
public record HealthResponse(string Status);

/// <summary>Body of GET /api/me: the signed-in user's login and roles, as Keycloak states them.</summary>
public record MeResponse(string Login, string[] Roles);

/// <summary>Exposed so the test project can host the API in memory.</summary>
public partial class Program;
