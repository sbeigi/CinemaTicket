using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ticketing.Infrastructure;

public sealed class TicketingDesignTimeDbContextFactory : IDesignTimeDbContextFactory<TicketingDbContext>
{
    public TicketingDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("CINEMATICKET_TICKETING_MIGRATIONS_CONNECTION_STRING")
            ?? "Host=localhost;Database=cinematicket_ticketing_design;Username=postgres;Password=postgres";
        var options = new DbContextOptionsBuilder<TicketingDbContext>()
            .UseNpgsql(connection, postgres => postgres.MigrationsHistoryTable(
                TicketingRegistration.MigrationsHistoryTable, TicketingDbContext.Schema))
            .Options;
        return new TicketingDbContext(options);
    }
}
