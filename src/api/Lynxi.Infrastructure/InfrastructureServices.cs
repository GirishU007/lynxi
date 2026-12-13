// src/api/Lynxi.Infrastructure/InfrastructureServices.cs
using Hangfire.PostgreSql;
using Lynxi.Infrastructure.Demo;
using Lynxi.Infrastructure.Persistence;
using Npgsql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lynxi.Infrastructure;

public static class InfrastructureServices
{
    /// <summary>
    /// Registers the database context on the application role's connection ("ConnectionStrings:App") with the tenant interceptor.
    /// Throws InvalidOperationException when the connection string is missing.
    /// </summary>
    public static IServiceCollection AddLynxiInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var app = configuration.GetConnectionString("App") ?? throw new InvalidOperationException("ConnectionStrings:App is not set.");
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<TenantContext>();
        services.AddScoped<TenantTransactionInterceptor>();
        services.AddDbContext<LynxiDbContext>((sp, options) => options
            .UseNpgsql(app)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<TenantTransactionInterceptor>()));
        return services;
    }

    /// <summary>The schema that holds Hangfire's job tables. They carry job names and practice ids, no patient data.</summary>
    public const string JobSchema = "hangfire";

    /// <summary>
    /// Applies pending migrations as the owner role ("ConnectionStrings:Owner"), installs the job tables and lets the application role use them.
    /// The API itself never connects as the owner.
    /// </summary>
    public static async Task MigrateAsync(IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        await using var db = OwnerContext(configuration);
        await db.Database.MigrateAsync(cancellationToken);

        await db.Database.OpenConnectionAsync(cancellationToken);
        PostgreSqlObjectsInstaller.Install((NpgsqlConnection)db.Database.GetDbConnection(), JobSchema);
        await db.Database.ExecuteSqlRawAsync(
            $"GRANT USAGE ON SCHEMA {JobSchema} TO {Rls.AppRole}; GRANT ALL ON ALL TABLES IN SCHEMA {JobSchema} TO {Rls.AppRole}; GRANT ALL ON ALL SEQUENCES IN SCHEMA {JobSchema} TO {Rls.AppRole};",
            cancellationToken);
    }

    /// <summary>Writes the fictional demo practice as the owner role. With onlyIfEmpty, does nothing when a practice already exists.</summary>
    public static async Task SeedDemoAsync(IConfiguration configuration, bool onlyIfEmpty, TimeProvider time, CancellationToken cancellationToken = default)
    {
        await using var db = OwnerContext(configuration);
        if (onlyIfEmpty && !await DemoSeeder.IsEmptyAsync(db, cancellationToken)) return;
        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(DemoSeeder.TimeZone)).DateTime);
        await DemoSeeder.ResetAsync(db, today, now, cancellationToken);
    }

    private static LynxiDbContext OwnerContext(IConfiguration configuration)
    {
        var owner = configuration.GetConnectionString("Owner") ?? throw new InvalidOperationException("ConnectionStrings:Owner is not set.");
        return new LynxiDbContext(new DbContextOptionsBuilder<LynxiDbContext>().UseNpgsql(owner).UseSnakeCaseNamingConvention().Options, new TenantContext());
    }
}
