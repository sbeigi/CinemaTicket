using System.Collections.ObjectModel;
using CinemaTicket.SharedKernel.Domain;

namespace Scheduling.Domain;
public readonly record struct ScreeningId
{
    public Guid Value { get; }
    public bool IsValid => Value != Guid.Empty;
    private ScreeningId(Guid value) => Value = value;
    public static ScreeningId New() => new(Guid.CreateVersion7());
    public static ScreeningId From(Guid value) => value == Guid.Empty ? throw new ArgumentException("Identifier cannot be empty.", nameof(value)) : new(value);
}
public sealed class ScreeningSeat
{
    public Guid SeatId { get; private set; }
    public string Number { get; private set; } = null!;
    public int Row { get; private set; }
    public int Position { get; private set; }
    public string Category { get; private set; } = null!;
    private ScreeningSeat() { }
    public ScreeningSeat(Guid seatId, string number, int row, int position, string category) =>
        (SeatId, Number, Row, Position, Category) = (seatId, number, row, position, category);
}
public sealed class Screening : AggregateRoot<ScreeningId>
{
    private readonly List<ScreeningSeat> _seats = [];
    public Guid CinemaId { get; private set; }
    public Guid AuditoriumId { get; private set; }
    public Guid MovieId { get; private set; }
    public DateTimeOffset StartsAtUtc { get; private set; }
    public int LayoutVersion { get; private set; }
    public IReadOnlyCollection<ScreeningSeat> Seats => new ReadOnlyCollection<ScreeningSeat>(_seats);
    private Screening() : base() { }
    public Screening(ScreeningId id, Guid cinemaId, Guid auditoriumId, Guid movieId, DateTimeOffset startsAtUtc, int layoutVersion, IEnumerable<ScreeningSeat> seats) : base(id)
    {
        if (!id.IsValid || cinemaId == Guid.Empty || auditoriumId == Guid.Empty || movieId == Guid.Empty) throw new ArgumentException("Identifiers must be nonempty.");
        if (startsAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Start time must be UTC.", nameof(startsAtUtc));
        CinemaId = cinemaId; AuditoriumId = auditoriumId; MovieId = movieId; StartsAtUtc = startsAtUtc; LayoutVersion = layoutVersion;
        _seats.AddRange(seats);
    }
}
