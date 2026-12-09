namespace Catalog.Domain.ValueObjects;

public sealed record SeatNumber
{
    public string Value { get; }
    private SeatNumber(string value) => Value = value;
    public static SeatNumber Create(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length is 0 or > 8 || normalized.Any(char.IsWhiteSpace)) throw new ArgumentException("Seat number must be 1 to 8 non-whitespace characters.", nameof(value));
        return new(normalized);
    }
    public override string ToString() => Value;
}
