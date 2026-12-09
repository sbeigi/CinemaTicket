namespace Catalog.Domain.ValueObjects;

public sealed record Address
{
    public string Country { get; }
    public string City { get; }
    public string Street { get; }
    public string? PostalCode { get; }
    private Address(string country, string city, string street, string? postalCode) =>
        (Country, City, Street, PostalCode) = (country, city, street, postalCode);
    public static Address Create(string country, string city, string street, string? postalCode = null) =>
        new(CinemaName.Normalize(country, nameof(country), 120), CinemaName.Normalize(city, nameof(city), 120),
            CinemaName.Normalize(street, nameof(street), 240), string.IsNullOrWhiteSpace(postalCode) ? null : postalCode.Trim());
}
