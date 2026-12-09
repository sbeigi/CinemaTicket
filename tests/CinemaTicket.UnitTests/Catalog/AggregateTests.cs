using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.Movies;
using Catalog.Domain.ValueObjects;
using Xunit;

namespace CinemaTicket.UnitTests.Catalog;

public sealed class AggregateTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static SeatSpecification Seat(int row = 1, int position = 1) => new(SeatId.New(), SeatNumber.Create($"{row}-{position}"), row, position, SeatType.Standard);
    private static Auditorium Auditorium() => global::Catalog.Domain.Auditoriums.Auditorium.Create(AuditoriumId.New(), CinemaId.New(), AuditoriumName.Create("Hall"), Now);

    [Fact]
    public void Cinema_lifecycle_records_only_successful_deactivation()
    {
        var cinema = Cinema.Create(CinemaId.New(), CinemaName.Create("Name"), Address.Create("IR", "Tehran", "Street", "A-12"), Now);
        cinema.Rename(CinemaName.Create("New")); cinema.ChangeAddress(Address.Create("IR", "Shiraz", "Street"));
        cinema.Deactivate(Now); cinema.Activate(); cinema.Deactivate(Now); cinema.Deactivate(Now);
        Assert.Equal(CinemaStatus.Inactive, cinema.Status); Assert.Equal("New", cinema.Name.Value); Assert.Equal("Shiraz", cinema.Address.City);
        Assert.Collection(cinema.PendingEvents, e => Assert.IsType<CinemaCreated>(e), e => Assert.IsType<CinemaDeactivated>(e));
    }

    [Fact]
    public void Auditorium_validates_layout_atomically_and_versions_changes()
    {
        var auditorium = Auditorium(); var seat = Seat();
        Assert.Equal(AuditoriumOutcome.NoEnabledSeats, auditorium.Activate()); Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout([seat], Now));
        Assert.Equal(1, auditorium.LayoutVersion); Assert.Equal(AuditoriumOutcome.Unchanged, auditorium.ConfigureLayout([seat], Now)); Assert.Equal(1, auditorium.LayoutVersion);
        Assert.Throws<ArgumentException>(() => auditorium.ConfigureLayout([seat, seat with { Id = SeatId.New() }], Now));
        Assert.Equal(seat.Id, Assert.Single(auditorium.Seats).Id); Assert.Equal(1, auditorium.PhysicalCapacity); Assert.Equal(1, auditorium.EnabledCapacity);
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.Activate()); Assert.Equal(AuditoriumOutcome.ActiveLayoutCannotChange, auditorium.ConfigureLayout([Seat()], Now));
        auditorium.Deactivate(Now); Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout([seat, Seat(1, 2)], Now));
        Assert.Equal(2, auditorium.LayoutVersion); Assert.Contains(auditorium.Seats, item => item.Id == seat.Id);
        Assert.Throws<NotSupportedException>(() => ((ICollection<Seat>)auditorium.Seats).Clear());
    }

    [Theory]
    [InlineData(0, 1, SeatType.Standard)]
    [InlineData(1, 0, SeatType.Standard)]
    [InlineData(1, 1, (SeatType)999)]
    public void Invalid_seat_is_rejected_without_state_change(int row, int position, SeatType type)
    {
        var auditorium = Auditorium(); var seat = Seat() with { Row = row, Position = position, Type = type };
        Assert.Throws<ArgumentException>(() => auditorium.ConfigureLayout([seat], Now));
        Assert.Empty(auditorium.Seats); Assert.Equal(0, auditorium.LayoutVersion); Assert.Single(auditorium.PendingEvents);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Movie_rejects_nonpositive_duration(int minutes) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Movie.Create(MovieId.New(), "Title", TimeSpan.FromMinutes(minutes), "PG", null, Now));

    [Fact]
    public void Movie_archive_prevents_reactivation_and_records_event()
    {
        var movie = Movie.Create(MovieId.New(), "Title", TimeSpan.FromMinutes(90), "PG", null, Now);
        movie.UpdateDuration(TimeSpan.FromMinutes(100)); movie.UpdateMetadata("12+", "Description"); Assert.Equal(MovieOutcome.Changed, movie.Activate());
        Assert.Equal(MovieOutcome.Changed, movie.Archive(Now)); Assert.Equal(MovieOutcome.Archived, movie.Activate()); Assert.Equal(MovieOutcome.Unchanged, movie.Archive(Now));
        Assert.Throws<InvalidOperationException>(() => movie.Rename("Other"));
        Assert.Equal(2, movie.PendingEvents.Count); Assert.Equal(Now, movie.PendingEvents.Last().OccurredAtUtc);
    }
}
