using Booking.Infrastructure.Persistence;
using CinemaTicket.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Booking.Infrastructure;

public sealed class BookingDbContext(DbContextOptions<BookingDbContext> options) : DbContext(options)
{
    public const string Schema = "booking";

    internal DbSet<ScreeningInventory> ScreeningInventories => Set<ScreeningInventory>();
    internal DbSet<InventorySeat> InventorySeats => Set<InventorySeat>();
    internal DbSet<Reservation> Reservations => Set<Reservation>();
    internal DbSet<ReservationSeat> ReservationSeats => Set<ReservationSeat>();
    internal DbSet<ReservationIdempotency> ReservationIdempotency => Set<ReservationIdempotency>();
    internal DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);
        OutboxMessage.Configure(modelBuilder, Schema);
    }
}
