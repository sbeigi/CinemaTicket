namespace Catalog.Domain.ValueObjects;

public sealed record CinemaName
{
    public string Value { get; }
    private CinemaName(string value) => Value = value;
    public static CinemaName Create(string value) => new(Normalize(value, nameof(value), 120));
    public override string ToString() => Value;
    internal static string Normalize(string value, string parameter, int maximumLength)
    {
        ArgumentNullException.ThrowIfNull(value, parameter);
        var normalized = value.Trim();
        if (normalized.Length is 0 || normalized.Length > maximumLength) throw new ArgumentException($"Value must contain 1 to {maximumLength} characters.", parameter);
        return normalized;
    }
}
