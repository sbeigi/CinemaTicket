using System.Collections.ObjectModel;
using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using CinemaTicket.SharedKernel.Domain;

namespace Catalog.Domain.Auditoriums;

public enum SeatType { Standard = 0, VIP = 1, Accessible = 2 }
public enum AuditoriumStatus { Inactive = 0, Active = 1 }
public enum AuditoriumOutcome { Changed, Unchanged, ActiveLayoutCannotChange, NoEnabledSeats, SeatIdentityReplacement }
public sealed record SeatSpecification(SeatId Id, SeatNumber Number, int Row, int Position, SeatType Type, bool Enabled = true);
public sealed record AuditoriumCreated(AuditoriumId AuditoriumId, CinemaId CinemaId, DateTimeOffset OccurredAtUtc) : IDomainEvent;
public sealed record AuditoriumLayoutChanged(AuditoriumId AuditoriumId, int LayoutVersion, DateTimeOffset OccurredAtUtc) : IDomainEvent;
public sealed record AuditoriumDeactivated(AuditoriumId AuditoriumId, DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed class Seat : Entity<SeatId>
{
    public SeatNumber Number { get; private set; } = null!;
    public int Row { get; private set; }
    public int Position { get; private set; }
    public SeatType Type { get; private set; }
    public bool Enabled { get; private set; }

    // Materialization path; domain-created seats still use validated specifications.
    private Seat() : base() { }

    internal Seat(SeatSpecification specification) : base(specification.Id) =>
        (Number, Row, Position, Type, Enabled) = (specification.Number, specification.Row, specification.Position, specification.Type, specification.Enabled);

    internal void UpdateFromLayout(SeatSpecification specification)
    {
        if (specification.Id != Id)
            throw new InvalidOperationException("A seat identity cannot be changed.");

        (Number, Row, Position, Type, Enabled) =
            (specification.Number, specification.Row, specification.Position, specification.Type, specification.Enabled);
    }
}

public sealed class Auditorium : AggregateRoot<AuditoriumId>
{
    private readonly List<Seat> _seats = [];
    private readonly ReadOnlyCollection<Seat> _view;
    public CinemaId CinemaId { get; }
    public AuditoriumName Name { get; private set; }
    public AuditoriumStatus Status { get; private set; }
    public int LayoutVersion { get; private set; }
    public long Revision { get; private set; }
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
    public void Rename(AuditoriumName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (Name == name) return;

        var revision = checked(Revision + 1);
        Name = name;
        Revision = revision;
    }
    public AuditoriumOutcome ConfigureLayout(IEnumerable<SeatSpecification> seats, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(seats);
        if (Status == AuditoriumStatus.Active) return AuditoriumOutcome.ActiveLayoutCannotChange;

        var proposed = seats.ToArray();

        var proposedIds = new HashSet<SeatId>();
        var proposedNumbers = new HashSet<SeatNumber>();
        var proposedPositions = new HashSet<(int Row, int Position)>();
        foreach (var seat in proposed)
        {
            if (seat is null || !seat.Id.IsValid || seat.Number is null || seat.Row <= 0 || seat.Position <= 0 || !Enum.IsDefined(seat.Type))
                throw new ArgumentException("Invalid seat specification.", nameof(seats));

            if (!proposedIds.Add(seat.Id) || !proposedNumbers.Add(seat.Number) || !proposedPositions.Add((seat.Row, seat.Position)))
                throw new ArgumentException("Seat IDs, numbers and positions must be unique.", nameof(seats));
        }

        var ordered = proposed.OrderBy(s => s.Row).ThenBy(s => s.Position).ToArray();

        var existingById = _seats.ToDictionary(seat => seat.Id);
        if (_seats.Count == ordered.Length && ordered.All(candidate =>
                existingById.TryGetValue(candidate.Id, out var existing) && Matches(existing, candidate)))
            return AuditoriumOutcome.Unchanged;

        // Preserve the established rejection for a new ID whose full prior layout signature
        // matches another existing seat. This signature is only a rejection check, never identity matching.
        var existingIdsBySignature = new Dictionary<SeatSignature, HashSet<SeatId>>();
        foreach (var existing in _seats)
        {
            var signature = SeatSignature.From(existing);
            if (!existingIdsBySignature.TryGetValue(signature, out var ids))
            {
                ids = [];
                existingIdsBySignature.Add(signature, ids);
            }
            ids.Add(existing.Id);
        }

        foreach (var candidate in ordered)
        {
            if (!existingById.ContainsKey(candidate.Id) &&
                existingIdsBySignature.ContainsKey(SeatSignature.From(candidate)))
                return AuditoriumOutcome.SeatIdentityReplacement;
        }

        var version = checked(LayoutVersion + 1);
        var revision = checked(Revision + 1);

        // Construct additions and compute event data before mutating retained seats.
        var additions = ordered
            .Where(specification => !existingById.ContainsKey(specification.Id))
            .Select(specification => new Seat(specification))
            .ToArray();
        var occurredAtUtc = now.ToUniversalTime();

        foreach (var specification in ordered)
            if (existingById.TryGetValue(specification.Id, out var existing))
                existing.UpdateFromLayout(specification);

        _seats.RemoveAll(existing => !proposedIds.Contains(existing.Id));
        _seats.AddRange(additions);
        _seats.Sort(static (left, right) =>
        {
            var rowOrder = left.Row.CompareTo(right.Row);
            return rowOrder != 0 ? rowOrder : left.Position.CompareTo(right.Position);
        });
        LayoutVersion = version;
        Revision = revision;
        RegisterDomainEvent(new AuditoriumLayoutChanged(Id, version, occurredAtUtc));
        return AuditoriumOutcome.Changed;
    }

    private static bool Matches(Seat seat, SeatSpecification specification) =>
        seat.Number == specification.Number &&
        seat.Row == specification.Row &&
        seat.Position == specification.Position &&
        seat.Type == specification.Type &&
        seat.Enabled == specification.Enabled;

    private readonly record struct SeatSignature(SeatNumber Number, int Row, int Position, SeatType Type, bool Enabled)
    {
        public static SeatSignature From(Seat seat) => new(seat.Number, seat.Row, seat.Position, seat.Type, seat.Enabled);
        public static SeatSignature From(SeatSpecification seat) => new(seat.Number, seat.Row, seat.Position, seat.Type, seat.Enabled);
    }
    public AuditoriumOutcome Activate()
    {
        if (Status == AuditoriumStatus.Active) return AuditoriumOutcome.Unchanged;
        if (EnabledCapacity == 0) return AuditoriumOutcome.NoEnabledSeats;
        var revision = checked(Revision + 1);
        Status = AuditoriumStatus.Active;
        Revision = revision;
        return AuditoriumOutcome.Changed;
    }
    public void Deactivate(DateTimeOffset now)
    {
        if (Status == AuditoriumStatus.Inactive) return;
        var revision = checked(Revision + 1);
        var occurredAtUtc = now.ToUniversalTime();
        Status = AuditoriumStatus.Inactive;
        Revision = revision;
        RegisterDomainEvent(new AuditoriumDeactivated(Id, occurredAtUtc));
    }
}
