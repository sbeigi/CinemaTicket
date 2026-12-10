using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using CinemaTicket.SharedKernel.Domain;

namespace Catalog.Domain.Cinemas;

public enum CinemaStatus { Inactive = 0, Active = 1 }
public sealed record CinemaCreated(CinemaId CinemaId, DateTimeOffset OccurredAtUtc) : IDomainEvent;
public sealed record CinemaDeactivated(CinemaId CinemaId, DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed class Cinema : AggregateRoot<CinemaId>
{
    public CinemaName Name { get; private set; } = null!;
    public Address Address { get; private set; } = null!;
    public CinemaStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    // Materialization path; public creation remains validated by Create.
    private Cinema() : base() { }
    private Cinema(CinemaId id, CinemaName name, Address address, DateTimeOffset now) : base(id)
    {
        Name = name; Address = address; CreatedAtUtc = now.ToUniversalTime();
    }
    public static Cinema Create(CinemaId id, CinemaName name, Address address, DateTimeOffset now)
    {
        if (!id.IsValid) throw new ArgumentException("Invalid cinema ID.", nameof(id));
        ArgumentNullException.ThrowIfNull(name); ArgumentNullException.ThrowIfNull(address);
        var cinema = new Cinema(id, name, address, now);
        cinema.RegisterDomainEvent(new CinemaCreated(id, cinema.CreatedAtUtc));
        return cinema;
    }
    public void Rename(CinemaName name) => Name = name ?? throw new ArgumentNullException(nameof(name));
    public void ChangeAddress(Address address) => Address = address ?? throw new ArgumentNullException(nameof(address));
    public void Activate() => Status = CinemaStatus.Active;
    public void Deactivate(DateTimeOffset now)
    {
        if (Status == CinemaStatus.Inactive) return;
        Status = CinemaStatus.Inactive;
        RegisterDomainEvent(new CinemaDeactivated(Id, now.ToUniversalTime()));
    }
}
