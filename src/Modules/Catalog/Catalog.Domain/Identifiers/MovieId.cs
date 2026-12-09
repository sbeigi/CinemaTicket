namespace Catalog.Domain.Identifiers;

public readonly record struct MovieId
{
    public Guid Value { get; }
    public bool IsValid => Value != Guid.Empty;
    private MovieId(Guid value) => Value = value;
    public static MovieId New() => new(Guid.CreateVersion7());
    public static MovieId From(Guid value) => value == Guid.Empty ? throw new ArgumentException("Identifier cannot be empty.", nameof(value)) : new(value);
    public override string ToString() => Value.ToString("D");
}
