using Catalog.Domain.Auditoriums;
using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using Xunit;

namespace CinemaTicket.UnitTests.Catalog;

public sealed class LayoutRegressionTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static Auditorium Create() => global::Catalog.Domain.Auditoriums.Auditorium.Create(AuditoriumId.New(), CinemaId.New(), AuditoriumName.Create("Hall"), Now);
    private static SeatSpecification Seat(int position) => new(SeatId.New(), SeatNumber.Create($"A{position}"), 1, position, SeatType.Standard);

    [Fact]
    public void Reordering_identical_layout_is_an_idempotent_no_op()
    {
        var hall = Create(); var a = Seat(1); var b = Seat(2);
        Assert.Equal(AuditoriumOutcome.Changed, hall.ConfigureLayout([a, b], Now));
        Assert.Equal(AuditoriumOutcome.Unchanged, hall.ConfigureLayout([b, a], Now));
        Assert.Equal(1, hall.LayoutVersion); Assert.Equal(2, hall.PendingEvents.Count);
    }

    [Theory]
    [InlineData("number")]
    [InlineData("position")]
    [InlineData("category")]
    [InlineData("enabled")]
    public void Changes_keep_identity_and_increment_layout_version(string change)
    {
        var hall = Create(); var seat = Seat(1); hall.ConfigureLayout([seat], Now);
        var changed = change switch
        {
            "number" => seat with { Number = SeatNumber.Create("B1") },
            "position" => seat with { Position = 2 },
            "category" => seat with { Type = SeatType.VIP },
            _ => seat with { Enabled = false }
        };
        Assert.Equal(AuditoriumOutcome.Changed, hall.ConfigureLayout([changed], Now));
        Assert.Equal(seat.Id, Assert.Single(hall.Seats).Id); Assert.Equal(2, hall.LayoutVersion);
    }

    [Fact]
    public void Identity_replacement_for_unchanged_seat_is_rejected_atomically()
    {
        var hall = Create(); var seat = Seat(1); hall.ConfigureLayout([seat], Now);
        var events = hall.PendingEvents.ToArray();
        Assert.Equal(AuditoriumOutcome.SeatIdentityReplacement, hall.ConfigureLayout([seat with { Id = SeatId.New() }], Now));
        Assert.Equal(seat.Id, Assert.Single(hall.Seats).Id); Assert.Equal(1, hall.LayoutVersion);
        Assert.Equal(AuditoriumStatus.Inactive, hall.Status); Assert.Equal(1, hall.PhysicalCapacity); Assert.Equal(1, hall.EnabledCapacity);
        Assert.Equal(events, hall.PendingEvents);
    }

    [Fact]
    public void All_disabled_layout_cannot_be_activated()
    {
        var hall = Create(); hall.ConfigureLayout([Seat(1) with { Enabled = false }], Now);
        Assert.Equal(AuditoriumOutcome.NoEnabledSeats, hall.Activate());
        Assert.Equal(1, hall.PhysicalCapacity); Assert.Equal(0, hall.EnabledCapacity);
    }
}
