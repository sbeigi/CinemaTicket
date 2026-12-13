namespace Booking.Infrastructure.Persistence;

internal sealed class ScreeningInventory
{
    public Guid ScreeningId { get; set; }
    public int LayoutVersion { get; set; }
    public required byte[] SnapshotHash { get; set; }
    public DateTimeOffset InitializedAtUtc { get; set; }
}

internal sealed class InventorySeat
{
    public Guid ScreeningId { get; set; }
    public Guid SeatId { get; set; }
    public required string Number { get; set; }
    public int Row { get; set; }
    public int Position { get; set; }
    public required string Category { get; set; }
    public short Availability { get; set; }
    public Guid? CurrentReservationId { get; set; }
}

internal sealed class Reservation
{
    public Guid Id { get; set; }
    public Guid ScreeningId { get; set; }
    public required string ActorId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public short Status { get; set; }
    public Guid? ConfirmingPaymentId { get; set; }
}

internal sealed class ReservationSeat
{
    public Guid ScreeningId { get; set; }
    public Guid ReservationId { get; set; }
    public Guid SeatId { get; set; }
}

internal sealed class ReservationIdempotency
{
    public required string ActorId { get; set; }
    public required string Operation { get; set; }
    public required string IdempotencyKey { get; set; }
    public short FingerprintVersion { get; set; }
    public required byte[] RequestFingerprint { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? ReservationId { get; set; }
    public Guid? ScreeningId { get; set; }
    public Guid[]? SeatIds { get; set; }
    public DateTimeOffset? OriginalCreatedAtUtc { get; set; }
    public DateTimeOffset? OriginalExpiresAtUtc { get; set; }
}

internal sealed class InboxMessage
{
    public required string Consumer { get; set; }
    public Guid MessageId { get; set; }
    public required string EventType { get; set; }
    public int ContractVersion { get; set; }
    public required byte[] PayloadFingerprint { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
}
