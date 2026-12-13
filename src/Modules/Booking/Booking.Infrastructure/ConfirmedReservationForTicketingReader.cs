using Booking.Contracts;
using Booking.Domain;
using Microsoft.EntityFrameworkCore;

namespace Booking.Infrastructure;

internal sealed class ConfirmedReservationForTicketingReader(BookingDbContext db) : IConfirmedReservationForTicketing
{
    public async Task<ConfirmedReservationForTicketing?> FindAsync(Guid reservationId, Guid paymentId, CancellationToken cancellationToken)
    {
        if (reservationId == Guid.Empty || paymentId == Guid.Empty) return null;

        var reservation = await db.Reservations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == reservationId && x.Status == (short)ReservationStatus.Confirmed &&
                x.ConfirmingPaymentId == paymentId, cancellationToken);
        if (reservation is null) return null;

        var seats = await db.ReservationSeats.AsNoTracking()
            .Where(x => x.ReservationId == reservationId && x.ScreeningId == reservation.ScreeningId)
            .OrderBy(x => x.SeatId).Select(x => x.SeatId).ToArrayAsync(cancellationToken);
        return seats.Length == 0 ? null : new ConfirmedReservationForTicketing(reservationId, paymentId, seats);
    }
}
