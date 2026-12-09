namespace Catalog.Domain.Identifiers;

public readonly record struct CinemaId
{
    public Guid Value { get; }
    public bool IsValid => Value != Guid.Empty;
    private CinemaId(Guid value) => Value = value;
    public static CinemaId New() => new(Guid.CreateVersion7());
    public static CinemaId From(Guid value) => value == Guid.Empty ? throw new ArgumentException("Identifier cannot be empty.", nameof(value)) : new(value);
    public override string ToString() => Value.ToString("D");
}
