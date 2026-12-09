using System.Collections.ObjectModel;
using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using CinemaTicket.SharedKernel.Domain;

namespace Catalog.Domain.Auditoriums;

public enum SeatType { Standard, VIP, Accessible }
public enum AuditoriumStatus { Inactive, Active }
public enum AuditoriumOutcome { Changed, Unchanged, ActiveLayoutCannotChange, NoEnabledSeats, SeatIdentityReplacement }
public sealed record SeatSpecification(SeatId Id, SeatNumber Number, int Row, int Position, SeatType Type, bool Enabled = true);
public sealed record AuditoriumCreated(AuditoriumId AuditoriumId, CinemaId CinemaId, DateTimeOffset OccurredAtUtc) : IDomainEvent;
public sealed record AuditoriumLayoutChanged(AuditoriumId AuditoriumId, int LayoutVersion, DateTimeOffset OccurredAtUtc) : IDomainEvent;
public sealed record AuditoriumDeactivated(AuditoriumId AuditoriumId, DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed class Seat : Entity<SeatId>
{
    public SeatNumber Number { get; }
    public int Row { get; }
    public int Position { get; }
    public SeatType Type { get; }
    public bool Enabled { get; }
    internal Seat(SeatSpecification specification) : base(specification.Id) =>
        (Number, Row, Position, Type, Enabled) = (specification.Number, specification.Row, specification.Position, specification.Type, specification.Enabled);
}

public sealed class Auditorium : AggregateRoot<AuditoriumId>
{
    private readonly List<Seat> _seats = [];
    private readonly ReadOnlyCollection<Seat> _view;
    public CinemaId CinemaId { get; }
    public AuditoriumName Name { get; private set; }
    public AuditoriumStatus Status { get; private set; }
    public int LayoutVersion { get; private set; }
    public IReadOnlyCollection<Seat> Seats => _view;
    public int PhysicalCapacity => _seats.Count;
    public int EnabledCapacity => _seats.Count(seat => seat.Enabled);
    private Auditorium(AuditoriumId id, CinemaId cinemaId, AuditoriumName name) : base(id)
    {
        CinemaId = cinemaId; Name = name; _view = _seats.AsReadOnly();
    }
    public static Auditorium Create(AuditoriumId id, CinemaId cinemaId, AuditoriumName name, DateTimeOffset now)
    {
        if (!id.IsValid) throw new ArgumentException("Invalid auditorium ID.", nameof(id));
        if (!cinemaId.IsValid) throw new ArgumentException("Invalid cinema ID.", nameof(cinemaId));
        ArgumentNullException.ThrowIfNull(name);
        var auditorium = new Auditorium(id, cinemaId, name);
        auditorium.RegisterDomainEvent(new AuditoriumCreated(id, cinemaId, now.ToUniversalTime()));
        return auditorium;
    }
    public void Rename(AuditoriumName name) => Name = name ?? throw new ArgumentNullException(nameof(name));
    public AuditoriumOutcome ConfigureLayout(IEnumerable<SeatSpecification> seats, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(seats);
        if (Status == AuditoriumStatus.Active) return AuditoriumOutcome.ActiveLayoutCannotChange;
        var proposed = seats.ToArray();
        if (proposed.Any(seat => seat is null || !seat.Id.IsValid || seat.Number is null || seat.Row <= 0 || seat.Position <= 0 || !Enum.IsDefined(seat.Type)))
            throw new ArgumentException("Invalid seat specification.", nameof(seats));
        if (proposed.Select(s => s.Id).Distinct().Count() != proposed.Length || proposed.Select(s => s.Number).Distinct().Count() != proposed.Length || proposed.Select(s => (s.Row, s.Position)).Distinct().Count() != proposed.Length)
            throw new ArgumentException("Seat IDs, numbers and positions must be unique.", nameof(seats));
        var ordered = proposed.OrderBy(s => s.Row).ThenBy(s => s.Position).ToArray();
        if (_seats.Select(s => new SeatSpecification(s.Id, s.Number, s.Row, s.Position, s.Type, s.Enabled)).SequenceEqual(ordered)) return AuditoriumOutcome.Unchanged;
        // A seat in the same position with the same attributes is retained, not replaced.
        if (ordered.Any(candidate => _seats.Any(existing => existing.Id != candidate.Id &&
            existing.Row == candidate.Row && existing.Position == candidate.Position &&
            existing.Number == candidate.Number && existing.Type == candidate.Type && existing.Enabled == candidate.Enabled)))
            return AuditoriumOutcome.SeatIdentityReplacement;
        var version = checked(LayoutVersion + 1);
        var replacement = ordered.Select(s => new Seat(s)).ToArray();
        _seats.Clear(); _seats.AddRange(replacement); LayoutVersion = version;
        RegisterDomainEvent(new AuditoriumLayoutChanged(Id, version, now.ToUniversalTime()));
        return AuditoriumOutcome.Changed;
    }
    public AuditoriumOutcome Activate()
    {
        if (Status == AuditoriumStatus.Active) return AuditoriumOutcome.Unchanged;
        if (EnabledCapacity == 0) return AuditoriumOutcome.NoEnabledSeats;
        Status = AuditoriumStatus.Active;
        return AuditoriumOutcome.Changed;
    }
    public void Deactivate(DateTimeOffset now)
    {
        if (Status == AuditoriumStatus.Inactive) return;
        Status = AuditoriumStatus.Inactive; RegisterDomainEvent(new AuditoriumDeactivated(Id, now.ToUniversalTime()));
    }
}
