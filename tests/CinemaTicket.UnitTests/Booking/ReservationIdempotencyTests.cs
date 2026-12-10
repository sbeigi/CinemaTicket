using Booking.Application;
using Xunit;

namespace CinemaTicket.UnitTests.Booking;

public sealed class ReservationIdempotencyTests
{
    [Fact]
    public void Version_one_fingerprint_matches_the_canonical_wire_independent_vector()
    {
        var screening = Guid.ParseExact("003de8101bd64c3c9915d9bb97d83346", "N");
        var firstSeat = Guid.ParseExact("0000000000000000000000000000000a", "N");
        var secondSeat = Guid.ParseExact("00000000000000000000000000000010", "N");
        const string expected = "27859015FF71C65B6F6411D0C2730B0530C477E2E3A9EEBAF97F600DFFCF4E22";

        Assert.Equal(1, ReservationIdempotency.FingerprintVersion);
        Assert.Equal(expected, Convert.ToHexString(ReservationIdempotency.ComputeFingerprint(screening, [secondSeat, firstSeat])));
        Assert.Equal(expected, Convert.ToHexString(ReservationIdempotency.ComputeFingerprint(screening, [firstSeat, secondSeat])));
    }
}
