namespace Catalog.Domain.Identifiers;

public readonly record struct AuditoriumId
{
    public Guid Value { get; }
    public bool IsValid => Value != Guid.Empty;
    private AuditoriumId(Guid value) => Value = value;
    public static AuditoriumId New() => new(Guid.CreateVersion7());
    public static AuditoriumId From(Guid value) => value == Guid.Empty ? throw new ArgumentException("Identifier cannot be empty.", nameof(value)) : new(value);
    public override string ToString() => Value.ToString("D");
}
