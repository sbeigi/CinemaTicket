namespace Catalog.Domain.Identifiers;

public readonly record struct SeatId
{
    public Guid Value { get; }
    public bool IsValid => Value != Guid.Empty;
    private SeatId(Guid value) => Value = value;
    public static SeatId New() => new(Guid.CreateVersion7());
    public static SeatId From(Guid value) => value == Guid.Empty ? throw new ArgumentException("Identifier cannot be empty.", nameof(value)) : new(value);
    public override string ToString() => Value.ToString("D");
}
