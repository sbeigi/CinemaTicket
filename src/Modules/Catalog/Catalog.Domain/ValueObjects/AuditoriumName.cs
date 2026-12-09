namespace Catalog.Domain.ValueObjects;

public sealed record AuditoriumName
{
    public string Value { get; }
    private AuditoriumName(string value) => Value = value;
    public static AuditoriumName Create(string value) => new(CinemaName.Normalize(value, nameof(value), 80));
    public override string ToString() => Value;
}
