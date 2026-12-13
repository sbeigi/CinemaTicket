namespace Payments.Domain;

public readonly record struct PaymentId(Guid Value);
public readonly record struct PaymentAttemptId(Guid Value);
public readonly record struct ProviderOperationId(Guid Value);

public enum PaymentStatus { Pending = 0, Unknown = 1, Captured = 2, Declined = 3, Unavailable = 4 }
public enum GatewayDecision { Unknown = 0, Captured = 1, Declined = 2, PermanentlyUnavailable = 3 }

public sealed class PaymentIntent
{
    private PaymentIntent() { }

    public PaymentId Id { get; private init; }
    public Guid ReservationId { get; private init; }
    public string ActorId { get; private init; } = null!;
    public long AmountMinor { get; private init; }
    public string Currency { get; private init; } = null!;
    public DateTimeOffset ExpiresAtUtc { get; private init; }
    public PaymentStatus Status { get; private set; }
    public int GatewayIndex { get; private set; }

    public static PaymentIntent Start(PaymentId id, Guid reservationId, string actorId, long amountMinor,
        string currency, DateTimeOffset expiresAtUtc)
    {
        if (id.Value == Guid.Empty || reservationId == Guid.Empty || amountMinor <= 0 ||
            string.IsNullOrWhiteSpace(actorId) || currency.Length != 3)
            throw new ArgumentException("Payment admission requires an identity, owner and valid price.");

        return new PaymentIntent
        {
            Id = id, ReservationId = reservationId, ActorId = actorId, AmountMinor = amountMinor,
            Currency = currency, ExpiresAtUtc = expiresAtUtc
        };
    }

    public void Apply(GatewayDecision decision, int gatewayCount, DateTimeOffset now)
    {
        if (Status is not (PaymentStatus.Pending or PaymentStatus.Unknown))
            throw new InvalidOperationException("A terminal charge cannot transition again.");

        switch (decision)
        {
            case GatewayDecision.Unknown:
                Status = PaymentStatus.Unknown;
                break;
            case GatewayDecision.Captured:
                Status = PaymentStatus.Captured;
                break;
            case GatewayDecision.Declined:
                Status = PaymentStatus.Declined;
                break;
            case GatewayDecision.PermanentlyUnavailable when GatewayIndex + 1 < gatewayCount && now < ExpiresAtUtc:
                GatewayIndex++;
                Status = PaymentStatus.Pending;
                break;
            case GatewayDecision.PermanentlyUnavailable:
                Status = PaymentStatus.Unavailable;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(decision));
        }
    }
}
