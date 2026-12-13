using Microsoft.EntityFrameworkCore;

namespace Ticketing.Infrastructure;

public sealed class TicketingDbContext(DbContextOptions<TicketingDbContext> options) : DbContext(options)
{
    public const string Schema = "ticketing";

    internal DbSet<TicketIssuanceRow> Issuances => Set<TicketIssuanceRow>();
    internal DbSet<TicketRow> Tickets => Set<TicketRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TicketingDbContext).Assembly);
    }
}

internal sealed class TicketIssuanceRow
{
    public Guid OperationId { get; set; }
    public Guid ReservationId { get; set; }
    public Guid PaymentId { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; }
}

internal sealed class TicketRow
{
    public Guid TicketId { get; set; }
    public Guid OperationId { get; set; }
    public Guid SeatId { get; set; }
}
