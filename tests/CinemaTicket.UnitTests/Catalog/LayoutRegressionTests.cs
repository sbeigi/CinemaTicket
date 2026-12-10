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

    [Fact]
    public void Meaningful_updates_preserve_retained_seat_objects_and_emit_one_layout_event()
    {
        var hall = Create();
        var first = Seat(1);
        var second = Seat(2);
        hall.ConfigureLayout([first, second], Now);
        var firstObject = Assert.Single(hall.Seats, seat => seat.Id == first.Id);
        var secondObject = Assert.Single(hall.Seats, seat => seat.Id == second.Id);
        var eventCount = hall.PendingEvents.Count;
        var added = Seat(3);

        Assert.Equal(AuditoriumOutcome.Changed, hall.ConfigureLayout(
        [
            first with { Number = SeatNumber.Create("VIP-1"), Type = SeatType.VIP },
            second,
            added
        ], Now));

        Assert.Same(firstObject, Assert.Single(hall.Seats, seat => seat.Id == first.Id));
        Assert.Same(secondObject, Assert.Single(hall.Seats, seat => seat.Id == second.Id));
        Assert.Equal("VIP-1", firstObject.Number.Value);
        Assert.Equal(SeatType.VIP, firstObject.Type);
        Assert.Equal(3, hall.PhysicalCapacity);
        Assert.Equal(3, hall.EnabledCapacity);
        Assert.Equal(2, hall.LayoutVersion);
        Assert.Equal(eventCount + 1, hall.PendingEvents.Count);
        Assert.Single(hall.PendingEvents.Skip(eventCount), domainEvent => domainEvent is AuditoriumLayoutChanged);
    }

    [Fact]
    public void Validation_failure_after_a_proposed_retained_seat_change_is_atomic()
    {
        var hall = Create();
        var first = Seat(1);
        var second = Seat(2);
        hall.ConfigureLayout([first, second], Now);
        var firstObject = Assert.Single(hall.Seats, seat => seat.Id == first.Id);
        var secondObject = Assert.Single(hall.Seats, seat => seat.Id == second.Id);
        var events = hall.PendingEvents.ToArray();

        Assert.Throws<ArgumentException>(() => hall.ConfigureLayout(
        [
            first with { Number = SeatNumber.Create("CHANGED"), Enabled = false },
            second with { Position = first.Position }
        ], Now));

        Assert.Same(firstObject, Assert.Single(hall.Seats, seat => seat.Id == first.Id));
        Assert.Same(secondObject, Assert.Single(hall.Seats, seat => seat.Id == second.Id));
        Assert.Equal(first.Number, firstObject.Number);
        Assert.Equal(first.Enabled, firstObject.Enabled);
        Assert.Equal(second.Position, secondObject.Position);
        Assert.Equal(2, hall.PhysicalCapacity);
        Assert.Equal(2, hall.EnabledCapacity);
        Assert.Equal(1, hall.LayoutVersion);
        Assert.Equal(events, hall.PendingEvents);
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
    public void Retained_seats_can_exchange_complete_number_and_position_attributes()
    {
        var hall = Create();
        var first = new SeatSpecification(SeatId.New(), SeatNumber.Create("S1"), 1, 1, SeatType.Standard);
        var second = new SeatSpecification(SeatId.New(), SeatNumber.Create("S2"), 1, 2, SeatType.VIP, Enabled: false);
        hall.ConfigureLayout([first, second], Now);
        var firstEntity = Assert.Single(hall.Seats, seat => seat.Id == first.Id);
        var secondEntity = Assert.Single(hall.Seats, seat => seat.Id == second.Id);
        var eventCount = hall.PendingEvents.Count;

        Assert.Equal(AuditoriumOutcome.Changed, hall.ConfigureLayout(
        [
            new(first.Id, second.Number, second.Row, second.Position, first.Type, first.Enabled),
            new(second.Id, first.Number, first.Row, first.Position, second.Type, second.Enabled)
        ], Now));

        Assert.Same(firstEntity, Assert.Single(hall.Seats, seat => seat.Id == first.Id));
        Assert.Same(secondEntity, Assert.Single(hall.Seats, seat => seat.Id == second.Id));
        Assert.Equal("S2", firstEntity.Number.Value);
        Assert.Equal((1, 2), (firstEntity.Row, firstEntity.Position));
        Assert.Equal("S1", secondEntity.Number.Value);
        Assert.Equal((1, 1), (secondEntity.Row, secondEntity.Position));
        Assert.Equal(SeatType.Standard, firstEntity.Type);
        Assert.True(firstEntity.Enabled);
        Assert.Equal(SeatType.VIP, secondEntity.Type);
        Assert.False(secondEntity.Enabled);
        Assert.Equal(2, hall.LayoutVersion);
        Assert.Equal(eventCount + 1, hall.PendingEvents.Count);
        Assert.Single(hall.PendingEvents.Skip(eventCount), item => item is AuditoriumLayoutChanged);
        Assert.Equal(2, hall.PhysicalCapacity);
        Assert.Equal(1, hall.EnabledCapacity);
    }

    [Fact]
    public void All_disabled_layout_cannot_be_activated()
    {
        var hall = Create(); hall.ConfigureLayout([Seat(1) with { Enabled = false }], Now);
        Assert.Equal(AuditoriumOutcome.NoEnabledSeats, hall.Activate());
        Assert.Equal(1, hall.PhysicalCapacity); Assert.Equal(0, hall.EnabledCapacity);
    }
}
