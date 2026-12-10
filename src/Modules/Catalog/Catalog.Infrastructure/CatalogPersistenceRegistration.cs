using Catalog.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Catalog.Infrastructure;

public static class CatalogPersistenceRegistration
{
    public const string ConnectionStringName = "Catalog";
    public const string MigrationsHistoryTable = "__CatalogMigrationsHistory";

    public static IServiceCollection AddCatalogPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Required connection string '{ConnectionStringName}' is missing. Configure it using ConnectionStrings:{ConnectionStringName}.");
        }

        services.AddDbContext<CatalogDbContext>(options =>
            options.UseNpgsql(connectionString, postgres =>
                postgres.MigrationsHistoryTable(MigrationsHistoryTable, CatalogDbContext.Schema)));

        services.AddScoped<ISchedulingCatalog, SchedulingCatalog>();

        services.AddHealthChecks()
            .AddCheck<CatalogDatabaseHealthCheck>("catalog-database", tags: ["ready"]);

        return services;
    }
}
