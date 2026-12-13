using Booking.Contracts;
using Booking.Domain;
using Microsoft.EntityFrameworkCore;

namespace Booking.Infrastructure;

internal sealed class ReservationPaymentWindowReader(BookingDbContext db) : IReservationPaymentWindowReader
{
    public Task<ReservationPaymentWindow?> FindOpenAsync(Guid reservationId, string actorId, CancellationToken cancellationToken) =>
        db.Reservations.FromSqlInterpolated($"""
            SELECT * FROM booking.reservations
            WHERE id = {reservationId} AND actor_id = {actorId}
              AND status = {(short)ReservationStatus.Held} AND expires_at_utc > clock_timestamp()
            """).Select(reservation => new ReservationPaymentWindow(reservation.Id, reservation.ExpiresAtUtc))
            .SingleOrDefaultAsync(cancellationToken);
}
