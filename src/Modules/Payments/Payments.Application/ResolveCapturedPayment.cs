using Booking.Contracts;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Application.Results;
using Payments.Contracts;

namespace Payments.Application;

public interface IPaymentBookingResolution
{
    Task<bool> IsRecordedCaptureAsync(PaymentCapturedV1 capture, CancellationToken token);
    Task RecordAsync(PaymentCapturedV1 capture, PaymentBookingDisposition disposition, CancellationToken token);
}

public sealed record ResolveCapturedPayment(PaymentCapturedV1 Capture) : ICommand<PaymentBookingDisposition>;

public sealed class ResolveCapturedPaymentHandler(IPaymentBookingResolution resolution, IReservationConfirmation booking)
    : ICommandHandler<ResolveCapturedPayment, PaymentBookingDisposition>
{
    public async Task<Result<PaymentBookingDisposition>> HandleAsync(ResolveCapturedPayment command, CancellationToken cancellationToken)
    {
        var capture = command.Capture;
        if (!await resolution.IsRecordedCaptureAsync(capture, cancellationToken))
            return Result<PaymentBookingDisposition>.Failure(new Error("Payments.Capture.IdentityMismatch",
                "The event does not identify a recorded capture.", ErrorType.Conflict));

        var outcome = await booking.ConfirmAsync(capture.ReservationId, capture.PaymentId, cancellationToken);
        var disposition = outcome.Outcome switch
        {
            ReservationConfirmationOutcome.Confirmed => PaymentBookingDisposition.Confirmed,
            ReservationConfirmationOutcome.Expired => PaymentBookingDisposition.Late,
            ReservationConfirmationOutcome.ConflictingPayment => PaymentBookingDisposition.Conflicting,
            _ => PaymentBookingDisposition.Rejected
        };

        await resolution.RecordAsync(capture, disposition, cancellationToken);
        return Result<PaymentBookingDisposition>.Success(disposition);
    }
}
