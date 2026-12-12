namespace Booking.Contracts;

/// <summary>Immutable Booking integration event for an expired reservation hold.</summary>
public sealed class ReservationExpiredV1
{
    public const string LogicalEventType = "Booking.ReservationExpired";
    public const int Version = 1;

    public ReservationExpiredV1(Guid messageId, DateTimeOffset occurredAtUtc, Guid? correlationId,
        Guid? causationId, Guid reservationId, Guid screeningId, IReadOnlyList<Guid> seatIds)
    {
        ArgumentNullException.ThrowIfNull(seatIds);
        MessageId = messageId;
        OccurredAtUtc = occurredAtUtc;
        CorrelationId = correlationId;
        CausationId = causationId;
        ReservationId = reservationId;
        ScreeningId = screeningId;
        SeatIds = Array.AsReadOnly(seatIds.ToArray());
    }

    public Guid MessageId { get; }
    public string EventType => LogicalEventType;
    public int ContractVersion => Version;
    public DateTimeOffset OccurredAtUtc { get; }
    public Guid? CorrelationId { get; }
    public Guid? CausationId { get; }
    public string SourceModule => "Booking";
    public Guid ReservationId { get; }
    public Guid ScreeningId { get; }
    public IReadOnlyList<Guid> SeatIds { get; }
}
