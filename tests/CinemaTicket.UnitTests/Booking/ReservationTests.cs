using Booking.Domain;
using Xunit;

namespace CinemaTicket.UnitTests.Booking;

public sealed class ReservationTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Deadline = Created.AddMinutes(5);

    [Fact]
    public void Hold_is_confirmable_immediately_before_the_deadline_and_then_remains_confirmed()
    {
        var reservation = Hold();
        Assert.False(reservation.TryExpire(Deadline.AddTicks(-1)));
        Assert.True(reservation.TryConfirm(Deadline.AddTicks(-1)));
        Assert.False(reservation.TryExpire(Deadline));
        Assert.False(reservation.TryConfirm(Deadline));
        Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
    }

    [Fact]
    public void Hold_expires_at_the_deadline_and_only_transitions_once()
    {
        var reservation = Hold();
        Assert.False(reservation.TryConfirm(Deadline));
        Assert.True(reservation.TryExpire(Deadline));
        Assert.False(reservation.TryExpire(Deadline));
        Assert.Equal(ReservationStatus.Expired, reservation.Status);
    }

    [Fact]
    public void Hold_requires_a_nondefault_id_and_copies_seat_ids()
    {
        var seat = Guid.NewGuid();
        Guid[] seats = [seat];
        Assert.Throws<ArgumentException>(() => Reservation.Hold(default, Guid.NewGuid(), "actor", seats, Created, Deadline));
        var hold = Reservation.Hold(ReservationId.New(), Guid.NewGuid(), "actor", seats, Created, Deadline);
        seats[0] = Guid.NewGuid();
        Assert.Equal(seat, Assert.Single(hold.SeatIds));
    }

    private static Reservation Hold() =>
        Reservation.Hold(ReservationId.New(), Guid.NewGuid(), "actor", [Guid.NewGuid()], Created, Deadline);
}
