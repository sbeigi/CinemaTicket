using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ticketing.Application;
using Ticketing.Contracts;

namespace Ticketing.Infrastructure;

public static class TicketingRegistration
{
    public const string ConnectionStringName = "Ticketing";
    public const string MigrationsHistoryTable = "__TicketingMigrationsHistory";

    public static IServiceCollection AddTicketing(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var connection = configuration.GetConnectionString(ConnectionStringName) ?? configuration.GetConnectionString("Catalog");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("A Ticketing or Catalog connection string is required.");

        services.AddDbContext<TicketingDbContext>(options => options.UseNpgsql(connection,
            postgres => postgres.MigrationsHistoryTable(MigrationsHistoryTable, TicketingDbContext.Schema)));
        services.AddScoped<TicketingStore>();
        services.AddScoped<ITicketIssuanceStore>(provider => provider.GetRequiredService<TicketingStore>());
        services.AddScoped<ITicketIssuer, TicketIssuer>();
        return services;
    }
}
