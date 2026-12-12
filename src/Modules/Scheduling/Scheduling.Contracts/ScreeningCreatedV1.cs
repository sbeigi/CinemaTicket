namespace Scheduling.Contracts;

/// <summary>Immutable wire contract announcing the complete seat snapshot for a screening.</summary>
public sealed class ScreeningCreatedV1
{
    public const string LogicalEventType = "Scheduling.ScreeningCreated";
    public const int Version = 1;

    public ScreeningCreatedV1(
        Guid messageId,
        DateTimeOffset occurredAtUtc,
        Guid? correlationId,
        Guid? causationId,
        Guid screeningId,
        int layoutVersion,
        IReadOnlyList<ScreeningSeatSnapshot> seats)
    {
        ArgumentNullException.ThrowIfNull(seats);
        MessageId = messageId;
        OccurredAtUtc = occurredAtUtc;
        CorrelationId = correlationId;
        CausationId = causationId;
        ScreeningId = screeningId;
        LayoutVersion = layoutVersion;
        Seats = Array.AsReadOnly(seats.ToArray());
    }

    public Guid MessageId { get; }
    public string EventType => LogicalEventType;
    public int ContractVersion => Version;
    public DateTimeOffset OccurredAtUtc { get; }
    public Guid? CorrelationId { get; }
    public Guid? CausationId { get; }
    public string SourceModule => "Scheduling";
    public Guid ScreeningId { get; }
    public int LayoutVersion { get; }
    public IReadOnlyList<ScreeningSeatSnapshot> Seats { get; }
}
