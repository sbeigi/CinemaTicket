namespace Booking.Contracts;

public enum ReservationConfirmationOutcome
{
    Confirmed = 0,
    NotFound = 1,
    Expired = 2,
    Rejected = 3,
    ConflictingPayment = 4
}

public sealed record ReservationConfirmationResult(Guid ReservationId, ReservationConfirmationOutcome Outcome);

/// <summary>Trusted module boundary for reservation confirmation.</summary>
public interface IReservationConfirmation
{
    Task<ReservationConfirmationResult> ConfirmAsync(Guid reservationId, CancellationToken cancellationToken);
    Task<ReservationConfirmationResult> ConfirmAsync(Guid reservationId, Guid paymentId, CancellationToken cancellationToken);
}

public sealed record ReservationPaymentWindow(Guid ReservationId, DateTimeOffset ExpiresAtUtc);

public interface IReservationPaymentWindowReader
{
    Task<ReservationPaymentWindow?> FindOpenAsync(Guid reservationId, string actorId, CancellationToken cancellationToken);
}
