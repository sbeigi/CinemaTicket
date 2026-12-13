using Booking.Contracts;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Application.Results;
using FluentValidation;
using Payments.Contracts;
using Payments.Domain;

namespace Payments.Application;

public sealed record PaymentDto(Guid Id, Guid ReservationId, long AmountMinor, string Currency,
    PaymentStatus Status, PaymentBookingDisposition BookingDisposition);

public sealed record InitiatePayment(Guid ReservationId, string ActorId, long AmountMinor, string Currency) : ICommand<PaymentDto>;
public sealed record GetPayment(Guid PaymentId, string ActorId) : IQuery<PaymentDto>;

public interface IPaymentIntents
{
    Task<PaymentDto?> FindAdmissionAsync(Guid reservationId, string actorId, CancellationToken token);
    Task<PaymentDto?> FindAsync(Guid paymentId, string actorId, CancellationToken token);
    Task<PaymentDto?> AdmitAsync(PaymentIntent intent, CancellationToken token);
}

public sealed class InitiatePaymentValidator : AbstractValidator<InitiatePayment>
{
    internal const long DemoAmountMinor = 1000;
    internal const string DemoCurrency = "USD";

    public InitiatePaymentValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty().WithErrorCode("Payments.ReservationId.Required");
        RuleFor(x => x.ActorId).Must(ValidActor).WithErrorCode("Payments.ActorId.Invalid");
        RuleFor(x => x.AmountMinor).Equal(DemoAmountMinor).WithErrorCode("Payments.Amount.Invalid");
        RuleFor(x => x.Currency).Equal(DemoCurrency, StringComparer.Ordinal).WithErrorCode("Payments.Currency.Invalid");
    }

    internal static bool ValidActor(string? value) => value is { Length: >= 1 and <= 128 } &&
        !char.IsWhiteSpace(value[0]) && !char.IsWhiteSpace(value[^1]) && !value.Any(char.IsControl);
}

public sealed class GetPaymentValidator : AbstractValidator<GetPayment>
{
    public GetPaymentValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty().WithErrorCode("Payments.PaymentId.Required");
        RuleFor(x => x.ActorId).Must(InitiatePaymentValidator.ValidActor).WithErrorCode("Payments.ActorId.Invalid");
    }
}

public sealed class InitiatePaymentHandler(IPaymentIntents intents, IReservationPaymentWindowReader reservations)
    : ICommandHandler<InitiatePayment, PaymentDto>
{
    public async Task<Result<PaymentDto>> HandleAsync(InitiatePayment command, CancellationToken cancellationToken)
    {
        var prior = await intents.FindAdmissionAsync(command.ReservationId, command.ActorId, cancellationToken);
        if (prior is not null)
            return Result<PaymentDto>.Success(prior);

        var window = await reservations.FindOpenAsync(command.ReservationId, command.ActorId, cancellationToken);
        if (window is null)
            return Result<PaymentDto>.Failure(new Error("Payments.Reservation.NotPayable",
                "An open reservation owned by the actor is required.", ErrorType.NotFound));

        var intent = PaymentIntent.Start(new PaymentId(Guid.CreateVersion7()), window.ReservationId,
            command.ActorId, command.AmountMinor, command.Currency, window.ExpiresAtUtc);
        var payment = await intents.AdmitAsync(intent, cancellationToken);
        return payment is null
            ? Result<PaymentDto>.Failure(new Error("Payments.Reservation.NotPayable",
                "An open reservation owned by the actor is required.", ErrorType.NotFound))
            : Result<PaymentDto>.Success(payment);
    }
}

public sealed class GetPaymentHandler(IPaymentIntents intents) : IQueryHandler<GetPayment, PaymentDto>
{
    public async Task<Result<PaymentDto>> HandleAsync(GetPayment query, CancellationToken cancellationToken)
    {
        var payment = await intents.FindAsync(query.PaymentId, query.ActorId, cancellationToken);
        return payment is null
            ? Result<PaymentDto>.Failure(new Error("Payments.Payment.NotFound", "Payment was not found.", ErrorType.NotFound))
            : Result<PaymentDto>.Success(payment);
    }
}
