using CinemaTicket.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scheduling.Application;
using Scheduling.Contracts;
using Scheduling.Domain;

namespace Scheduling.Infrastructure;
public static class SchedulingRegistration
{
    public const string MigrationsHistoryTable = "__SchedulingMigrationsHistory";
    public static IServiceCollection AddScheduling(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("Scheduling") ?? configuration.GetConnectionString("Catalog");
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("A Scheduling or Catalog connection string is required.");
        services.AddDbContext<SchedulingDbContext>(options => options.UseNpgsql(connection, pg => pg.MigrationsHistoryTable(MigrationsHistoryTable, SchedulingDbContext.Schema)));
        services.AddScoped<IScreeningStore, ScreeningStore>();
        services.AddScoped<IScreeningSnapshotReader, ScreeningSnapshotReader>();
        services.AddCommandHandler<CreateScreeningCommand, ScreeningDto, CreateScreeningHandler>();
        services.AddQueryHandler<GetScreeningQuery, ScreeningDto, GetScreeningHandler>();
        return services;
    }
}
internal sealed class ScreeningStore(SchedulingDbContext db) : IScreeningStore
{
    public async Task AddAsync(Screening screening, CancellationToken cancellationToken)
    {
        db.Screenings.Add(screening);
        await db.SaveChangesAsync(cancellationToken);
    }
    public Task<Screening?> FindAsync(ScreeningId id, CancellationToken cancellationToken) =>
        db.Screenings.AsNoTracking().Include(x => x.Seats).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
}
