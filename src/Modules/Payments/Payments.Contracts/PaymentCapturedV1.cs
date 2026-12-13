namespace Payments.Contracts;

public sealed record PaymentCapturedV1(Guid MessageId, DateTimeOffset OccurredAtUtc, Guid PaymentId,
    Guid ReservationId, long AmountMinor, string Currency)
{
    public const string LogicalEventType = "Payments.PaymentCaptured";
    public const int Version = 1;
}

public sealed record PaymentBookingResolvedV1(Guid MessageId, DateTimeOffset OccurredAtUtc, Guid PaymentId,
    Guid ReservationId, PaymentBookingDisposition Disposition)
{
    public const string LogicalEventType = "Payments.PaymentBookingResolved";
    public const int Version = 1;
}

public enum PaymentBookingDisposition
{
    Pending = 0,
    Confirmed = 1,
    Late = 2,
    Conflicting = 3,
    Rejected = 4
}
