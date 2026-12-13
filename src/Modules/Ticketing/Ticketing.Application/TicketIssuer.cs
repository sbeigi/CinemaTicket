using Booking.Contracts;
using Ticketing.Contracts;

namespace Ticketing.Application;

public interface ITicketIssuanceStore
{
    Task<TicketIssuanceOutcome> IssueAsync(Guid operationId, Guid reservationId, Guid paymentId,
        IReadOnlyList<Guid> seatIds, CancellationToken token);
}

public sealed class TicketIssuer(IConfirmedReservationForTicketing confirmedReservations, ITicketIssuanceStore store) : ITicketIssuer
{
    public async Task<TicketIssuanceOutcome> IssueAsync(Guid operationId, Guid reservationId, Guid paymentId, CancellationToken token)
    {
        if (operationId == Guid.Empty || reservationId == Guid.Empty || paymentId == Guid.Empty)
            return TicketIssuanceOutcome.Rejected;

        var reservation = await confirmedReservations.FindAsync(reservationId, paymentId, token);
        if (reservation is null || reservation.SeatIds.Count is < 1 or > 20 ||
            reservation.SeatIds.Any(id => id == Guid.Empty) || reservation.SeatIds.Distinct().Count() != reservation.SeatIds.Count)
            return TicketIssuanceOutcome.Rejected;

        return await store.IssueAsync(operationId, reservationId, paymentId, reservation.SeatIds, token);
    }
}
