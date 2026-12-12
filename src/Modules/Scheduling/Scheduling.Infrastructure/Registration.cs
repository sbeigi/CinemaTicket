using CinemaTicket.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scheduling.Application;
using Scheduling.Contracts;
using Scheduling.Domain;
using CinemaTicket.Infrastructure.Messaging;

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
        var messageId = Guid.CreateVersion7();
        var utcNow = DateTimeOffset.UtcNow;
        var occurredAt = new DateTimeOffset(utcNow.UtcTicks - utcNow.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
        var message = new ScreeningCreatedV1(messageId, occurredAt, screening.Id.Value, null, screening.Id.Value,
            screening.LayoutVersion, screening.Seats.OrderBy(x => x.Row).ThenBy(x => x.Position)
                .Select(x => new ScreeningSeatSnapshot(x.SeatId, x.Number, x.Row, x.Position, x.Category)).ToArray());
        db.Set<OutboxMessage>().Add(OutboxMessage.Create(message.MessageId, ScreeningCreatedV1.LogicalEventType,
            ScreeningCreatedV1.Version, occurredAt, message.CorrelationId!.Value, message.CausationId, message));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
    public Task<Screening?> FindAsync(ScreeningId id, CancellationToken cancellationToken) =>
        db.Screenings.AsNoTracking().Include(x => x.Seats).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
}
