namespace Booking.Domain;

public enum SeatAvailability
{
    Available = 0,
    Held = 1,
    Booked = 2
}

public enum ReservationStatus
{
    Held = 0,
    Confirmed = 1,
    Expired = 2
}

public sealed class Reservation
{
    public const int MaximumActorLength = 128;
    public const int MaximumSeatCount = 20;

    public ReservationId Id { get; }
    public Guid ScreeningId { get; }
    public string ActorId { get; }
    public IReadOnlyList<Guid> SeatIds { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset ExpiresAtUtc { get; }
    public ReservationStatus Status { get; private set; }

    private Reservation(ReservationId id, Guid screeningId, string actorId, IReadOnlyList<Guid> seatIds,
        DateTimeOffset createdAtUtc, DateTimeOffset expiresAtUtc, ReservationStatus status)
    {
        if (!id.IsValid) throw new ArgumentException("Reservation id is required.", nameof(id));
        if (screeningId == Guid.Empty) throw new ArgumentException("Screening id is required.", nameof(screeningId));
        if (!IsValidActorId(actorId)) throw new ArgumentException("Actor id is invalid.", nameof(actorId));
        ArgumentNullException.ThrowIfNull(seatIds);
        var ids = seatIds.ToArray();
        if (ids.Length is < 1 or > MaximumSeatCount || ids.Any(x => x == Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new ArgumentException("A reservation must contain 1 to 20 distinct seat ids.", nameof(seatIds));
        if (createdAtUtc.Offset != TimeSpan.Zero || expiresAtUtc.Offset != TimeSpan.Zero || expiresAtUtc <= createdAtUtc)
            throw new ArgumentException("Reservation timestamps must be UTC and expiration must follow creation.");
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        Id = id;
        ScreeningId = screeningId;
        ActorId = actorId;
        SeatIds = Array.AsReadOnly(ids);
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
        Status = status;
    }

    public static bool IsValidActorId(string? value) => value is { Length: >= 1 and <= MaximumActorLength } &&
        !char.IsWhiteSpace(value[0]) && !char.IsWhiteSpace(value[^1]) && !value.Any(char.IsControl);

    public static Reservation Hold(ReservationId id, Guid screeningId, string actorId, IReadOnlyList<Guid> seatIds,
        DateTimeOffset createdAtUtc, DateTimeOffset expiresAtUtc) =>
        new(id, screeningId, actorId, seatIds, createdAtUtc, expiresAtUtc, ReservationStatus.Held);

    public static Reservation Rehydrate(ReservationId id, Guid screeningId, string actorId, IReadOnlyList<Guid> seatIds,
        DateTimeOffset createdAtUtc, DateTimeOffset expiresAtUtc, ReservationStatus status) =>
        new(id, screeningId, actorId, seatIds, createdAtUtc, expiresAtUtc, status);

    public bool TryConfirm(DateTimeOffset nowUtc)
    {
        if (nowUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Current time must be UTC.", nameof(nowUtc));
        if (Status != ReservationStatus.Held || nowUtc >= ExpiresAtUtc) return false;
        Status = ReservationStatus.Confirmed;
        return true;
    }

    public bool TryExpire(DateTimeOffset nowUtc)
    {
        if (nowUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Current time must be UTC.", nameof(nowUtc));
        if (Status != ReservationStatus.Held || nowUtc < ExpiresAtUtc) return false;
        Status = ReservationStatus.Expired;
        return true;
    }
}
