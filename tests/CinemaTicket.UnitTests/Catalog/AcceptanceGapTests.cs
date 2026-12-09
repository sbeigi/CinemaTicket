using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.Movies;
using Catalog.Domain.ValueObjects;
using Xunit;

namespace CinemaTicket.UnitTests.Catalog;

public sealed class AcceptanceGapTests
{
    private static readonly DateTimeOffset Time = new(2025, 1, 1, 10, 0, 0, TimeSpan.FromHours(2));
    private static Auditorium Hall() => Auditorium.Create(AuditoriumId.New(), CinemaId.New(), AuditoriumName.Create("Hall"), Time);
    private static SeatSpecification Seat(int number) => new(SeatId.New(), SeatNumber.Create($"A{number}"), 1, number, SeatType.Standard);

    [Theory]
    [InlineData("id")]
    [InlineData("number")]
    [InlineData("position")]
    public void Duplicate_seat_data_is_rejected_without_changing_layout_or_events(string duplicate)
    {
        var hall = Hall(); var original = Seat(1); hall.ConfigureLayout([original], Time);
        var originalObject = Assert.Single(hall.Seats);
        var events = hall.PendingEvents.ToArray(); var other = Seat(2);
        other = duplicate switch { "id" => other with { Id = original.Id }, "number" => other with { Number = original.Number }, _ => other with { Position = original.Position } };
        Assert.Throws<ArgumentException>(() => hall.ConfigureLayout([original, other], Time));
        var actual = Assert.Single(hall.Seats);
        Assert.Same(originalObject, actual);
        Assert.Equal(original.Id, actual.Id); Assert.Equal(original.Number, actual.Number);
        Assert.Equal(original.Row, actual.Row); Assert.Equal(original.Position, actual.Position);
        Assert.Equal(original.Type, actual.Type); Assert.Equal(original.Enabled, actual.Enabled);
        Assert.Equal(1, hall.LayoutVersion); Assert.Equal(1, hall.PhysicalCapacity); Assert.Equal(1, hall.EnabledCapacity);
        Assert.Equal(AuditoriumStatus.Inactive, hall.Status); Assert.Equal(events, hall.PendingEvents);
    }

    [Fact]
    public void Removing_seat_increments_version_and_preserves_retained_identity()
    {
        var hall = Hall(); var first = Seat(1); var second = Seat(2);
        hall.ConfigureLayout([first, second], Time);
        Assert.Equal(AuditoriumOutcome.Changed, hall.ConfigureLayout([second], Time));
        Assert.Equal(2, hall.LayoutVersion); Assert.Equal(second.Id, Assert.Single(hall.Seats).Id);
    }

    [Fact]
    public void New_id_and_changed_attributes_are_treated_as_removal_and_addition()
    {
        var hall = Hall(); var first = Seat(1); hall.ConfigureLayout([first], Time);
        var replacement = first with { Id = SeatId.New(), Type = SeatType.VIP };
        Assert.Equal(AuditoriumOutcome.Changed, hall.ConfigureLayout([replacement], Time));
        Assert.Equal(replacement.Id, Assert.Single(hall.Seats).Id); Assert.Equal(2, hall.LayoutVersion);
    }

    [Fact]
    public void Default_ids_and_null_names_are_rejected()
    {
        var address = Address.Create("IR", "Tehran", "Street");
        Assert.Throws<ArgumentException>(() => Cinema.Create(default, CinemaName.Create("Cinema"), address, Time));
        Assert.Throws<ArgumentNullException>(() => Cinema.Create(CinemaId.New(), null!, address, Time));
        Assert.Throws<ArgumentNullException>(() => Cinema.Create(CinemaId.New(), CinemaName.Create("Cinema"), null!, Time));
        Assert.Throws<ArgumentException>(() => Auditorium.Create(default, CinemaId.New(), AuditoriumName.Create("Hall"), Time));
        Assert.Throws<ArgumentException>(() => Auditorium.Create(AuditoriumId.New(), default, AuditoriumName.Create("Hall"), Time));
        Assert.Throws<ArgumentNullException>(() => Auditorium.Create(AuditoriumId.New(), CinemaId.New(), null!, Time));
        Assert.Throws<ArgumentException>(() => Movie.Create(default, "Film", TimeSpan.FromMinutes(90), "PG", null, Time));
        Assert.Throws<ArgumentException>(() => Hall().ConfigureLayout([Seat(1) with { Id = default }], Time));
    }

    [Fact]
    public void Event_payloads_and_order_use_utc_and_original_identifiers()
    {
        var cinemaId = CinemaId.New(); var cinema = Cinema.Create(cinemaId, CinemaName.Create("Cinema"), Address.Create("IR", "Tehran", "Street"), Time);
        cinema.Activate(); cinema.Deactivate(Time.AddHours(1));
        var created = Assert.IsType<CinemaCreated>(cinema.PendingEvents.First()); var closed = Assert.IsType<CinemaDeactivated>(cinema.PendingEvents.Last());
        Assert.Equal(cinemaId, created.CinemaId); Assert.Equal(Time.ToUniversalTime(), created.OccurredAtUtc);
        Assert.Equal(cinemaId, closed.CinemaId); Assert.Equal(Time.AddHours(1).ToUniversalTime(), closed.OccurredAtUtc);
        var hall = Hall(); var hallId = hall.Id; var owner = hall.CinemaId; hall.ConfigureLayout([Seat(1)], Time); hall.Activate(); hall.Deactivate(Time.AddHours(1));
        var events = hall.PendingEvents.ToArray(); var hCreated = Assert.IsType<AuditoriumCreated>(events[0]);
        Assert.Equal(hallId, hCreated.AuditoriumId); Assert.Equal(owner, hCreated.CinemaId); Assert.Equal(Time.ToUniversalTime(), hCreated.OccurredAtUtc);
        var layout = Assert.IsType<AuditoriumLayoutChanged>(events[1]); Assert.Equal(hallId, layout.AuditoriumId); Assert.Equal(1, layout.LayoutVersion); Assert.Equal(Time.ToUniversalTime(), layout.OccurredAtUtc);
        var hClosed = Assert.IsType<AuditoriumDeactivated>(events[2]); Assert.Equal(hallId, hClosed.AuditoriumId); Assert.Equal(Time.AddHours(1).ToUniversalTime(), hClosed.OccurredAtUtc);
        var id = MovieId.New(); var movie = Movie.Create(id, "Film", TimeSpan.FromMinutes(1), "PG", null, Time); movie.Archive(Time.AddHours(1));
        var mCreated = Assert.IsType<MovieCreated>(movie.PendingEvents.First()); var archived = Assert.IsType<MovieArchived>(movie.PendingEvents.Last());
        Assert.Equal(id, mCreated.MovieId); Assert.Equal(Time.ToUniversalTime(), mCreated.OccurredAtUtc);
        Assert.Equal(id, archived.MovieId); Assert.Equal(Time.AddHours(1).ToUniversalTime(), archived.OccurredAtUtc);
    }

    [Fact]
    public void Public_aggregate_and_seat_properties_cannot_be_set()
    {
        foreach (var type in new[] { typeof(Cinema), typeof(Auditorium), typeof(Seat), typeof(Movie), typeof(Address) })
            Assert.All(type.GetProperties(), property => Assert.False(property.SetMethod?.IsPublic == true, $"{type.Name}.{property.Name}"));
        var hall = Hall(); hall.ConfigureLayout([Seat(1)], Time);
        Assert.Throws<NotSupportedException>(() => ((ICollection<Seat>)hall.Seats).Clear());
    }
}
