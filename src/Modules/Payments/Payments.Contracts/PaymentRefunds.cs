namespace Payments.Contracts;

public enum PaymentRefundOutcome
{
    Refunded,
    Retry,
    Rejected
}

public interface IPaymentRefunds
{
    Task<PaymentRefundOutcome> RefundAsync(Guid operationId, Guid paymentId, Guid reservationId,
        CancellationToken token);
}
