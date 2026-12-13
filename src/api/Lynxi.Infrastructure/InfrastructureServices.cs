// src/api/Lynxi.Infrastructure/InfrastructureServices.cs
using Lynxi.Infrastructure.Persistence;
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

    /// <summary>Applies pending migrations as the owner role ("ConnectionStrings:Owner"). The API itself never connects as the owner afterwards.</summary>
    public static async Task MigrateAsync(IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        var owner = configuration.GetConnectionString("Owner") ?? throw new InvalidOperationException("ConnectionStrings:Owner is not set.");
        var options = new DbContextOptionsBuilder<LynxiDbContext>().UseNpgsql(owner).UseSnakeCaseNamingConvention().Options;
        await using var db = new LynxiDbContext(options, new TenantContext());
        await db.Database.MigrateAsync(cancellationToken);
    }
}
