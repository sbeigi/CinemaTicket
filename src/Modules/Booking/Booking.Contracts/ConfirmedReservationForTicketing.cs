namespace Booking.Contracts;

/// <summary>A confirmed reservation with the payment that permanently confirmed it.</summary>
public sealed record ConfirmedReservationForTicketing(Guid ReservationId, Guid PaymentId, IReadOnlyList<Guid> SeatIds);

/// <summary>Read-only module boundary used by Ticketing to validate an issuance request.</summary>
public interface IConfirmedReservationForTicketing
{
    Task<ConfirmedReservationForTicketing?> FindAsync(Guid reservationId, Guid paymentId, CancellationToken cancellationToken);
}
