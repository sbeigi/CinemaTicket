using Fulfillment.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fulfillment.Infrastructure;

public static class FulfillmentRegistration
{
    public const string MigrationsHistoryTable = "__FulfillmentMigrationsHistory";

    public static IServiceCollection AddFulfillmentPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("Fulfillment") ?? configuration.GetConnectionString("Catalog");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("A Fulfillment or Catalog connection string is required.");

        services.AddDbContext<FulfillmentDbContext>(options => options
            .UseNpgsql(connection, postgres => postgres.MigrationsHistoryTable(MigrationsHistoryTable, FulfillmentDbContext.Schema))
            .ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.SaveChangesFailed, CoreEventId.QueryIterationFailed)));
        services.AddScoped<IFulfillmentStore, FulfillmentStore>();

        var setting = configuration["Fulfillment:Worker:Enabled"];
        if (setting is not null)
        {
            if (!bool.TryParse(setting, out var enabled))
                throw new InvalidOperationException("Fulfillment:Worker:Enabled must be true or false.");
            if (enabled)
                services.AddHostedService<FulfillmentWorker>();
        }

        return services;
    }
}
