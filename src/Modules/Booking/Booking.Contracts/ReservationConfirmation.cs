namespace Booking.Contracts;

public enum ReservationConfirmationOutcome
{
    Confirmed = 0,
    NotFound = 1,
    Expired = 2,
    Rejected = 3
}

public sealed record ReservationConfirmationResult(Guid ReservationId, ReservationConfirmationOutcome Outcome);

/// <summary>Trusted module boundary for a later Payments integration; it is not an HTTP API.</summary>
public interface IReservationConfirmation
{
    Task<ReservationConfirmationResult> ConfirmAsync(Guid reservationId, CancellationToken cancellationToken);
}
