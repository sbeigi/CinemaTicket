namespace Booking.Domain;

public readonly record struct ReservationId
{
    public Guid Value { get; }
    public bool IsValid => Value != Guid.Empty;

    private ReservationId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("Reservation id cannot be empty.", nameof(value));
        Value = value;
    }

    public static ReservationId New() => new(Guid.NewGuid());
    public static ReservationId From(Guid value) => new(value);
    public override string ToString() => Value.ToString();
}
