namespace Fulfillment.Domain;

public readonly record struct FulfillmentId(Guid Value);

public enum FulfillmentState
{
    AwaitingPayment = 0,
    AwaitingConfirmation = 1,
    TicketPending = 2,
    RefundPending = 3,
    TicketIssued = 4,
    Refunded = 5,
    Expired = 6,
    ReviewRequired = 7
}

public enum FulfillmentSignalKind { ReservationHeld, ReservationExpired, PaymentCaptured, BookingConfirmed, BookingRejected }
public enum FulfillmentEffect { IssueTickets = 1, RefundPayment = 2 }
public enum FulfillmentWorkOutcome { Completed, Retry, Rejected }

public sealed class FulfillmentProcess
{
    private FulfillmentProcess() { }

    public FulfillmentId Id { get; private init; }
    public Guid? PaymentId { get; private set; }
    public Guid? OperationId { get; private set; }
    public FulfillmentEffect? Effect { get; private set; }
    public FulfillmentState State { get; private set; }

    public bool Observe(FulfillmentSignalKind kind, Guid? paymentId, Guid operationId)
    {
        switch (kind)
        {
            case FulfillmentSignalKind.ReservationHeld:
                return true;
            case FulfillmentSignalKind.ReservationExpired:
                if (State == FulfillmentState.AwaitingPayment)
                    State = FulfillmentState.Expired;
                return true;
            case FulfillmentSignalKind.PaymentCaptured:
                if (!BindPayment(paymentId))
                    return false;
                if (State is FulfillmentState.AwaitingPayment or FulfillmentState.Expired)
                    State = FulfillmentState.AwaitingConfirmation;
                return true;
            case FulfillmentSignalKind.BookingConfirmed:
                return ObserveResolution(paymentId, operationId, FulfillmentEffect.IssueTickets, FulfillmentState.TicketPending);
            case FulfillmentSignalKind.BookingRejected:
                return ObserveResolution(paymentId, operationId, FulfillmentEffect.RefundPayment, FulfillmentState.RefundPending);
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    public void Finish(FulfillmentWorkOutcome outcome)
    {
        if (State is not (FulfillmentState.TicketPending or FulfillmentState.RefundPending))
            throw new InvalidOperationException("A process without pending work cannot finish an operation.");

        State = outcome switch
        {
            FulfillmentWorkOutcome.Completed => Effect == FulfillmentEffect.IssueTickets
                ? FulfillmentState.TicketIssued : FulfillmentState.Refunded,
            FulfillmentWorkOutcome.Rejected => FulfillmentState.ReviewRequired,
            FulfillmentWorkOutcome.Retry => State,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };
    }

    private bool BindPayment(Guid? paymentId)
    {
        if (!paymentId.HasValue || paymentId.Value == Guid.Empty || (PaymentId.HasValue && PaymentId != paymentId))
            return false;
        PaymentId = paymentId;
        return true;
    }

    private bool ObserveResolution(Guid? paymentId, Guid operationId, FulfillmentEffect effect, FulfillmentState next)
    {
        if (Effect.HasValue && Effect != effect)
            return false;
        if (!BindPayment(paymentId))
            return false;
        if (!Effect.HasValue)
        {
            if (operationId == Guid.Empty)
                throw new ArgumentException("A process effect requires an operation identity.", nameof(operationId));
            Effect = effect;
            OperationId = operationId;
            State = next;
        }

        return true;
    }
}
