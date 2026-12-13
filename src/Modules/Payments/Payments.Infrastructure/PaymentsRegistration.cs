using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Payments.Application;

namespace Payments.Infrastructure;

public static class PaymentsRegistration
{
    public const string MigrationsHistoryTable = "__PaymentsMigrationsHistory";

    public static IServiceCollection AddPaymentsPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("Payments") ?? configuration.GetConnectionString("Catalog");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("A Payments or Catalog connection string is required.");

        // Each simulator call uses its own context and transaction boundary.
        services.AddDbContextFactory<PaymentsDbContext>(options => options
            .UseNpgsql(connection, postgres => postgres.MigrationsHistoryTable(MigrationsHistoryTable, PaymentsDbContext.Schema))
            .ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.SaveChangesFailed, CoreEventId.QueryIterationFailed)));
        services.AddScoped<PaymentStore>();
        services.AddScoped<IPaymentIntents>(provider => provider.GetRequiredService<PaymentStore>());
        services.AddScoped<IPaymentBookingResolution, PaymentBookingResolution>();
        services.AddSimulatedRefunds(configuration);
        return services;
    }
}
