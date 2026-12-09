using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using Xunit;

namespace CinemaTicket.UnitTests.Catalog;

public sealed class DomainValueTests
{
    [Fact]
    public void Names_are_trimmed_and_value_equal()
    {
        var first = CinemaName.Create("  Grand Cinema "); var second = CinemaName.Create("Grand Cinema");
        Assert.Equal(first, second); Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, CinemaName.Create("Other Cinema"));
        Assert.Null(typeof(CinemaName).GetProperty(nameof(CinemaName.Value))!.SetMethod);
        Assert.Throws<ArgumentException>(() => CinemaName.Create("  "));
        Assert.Throws<ArgumentNullException>(() => CinemaName.Create(null!));
        Assert.Equal("Auditorium 1", AuditoriumName.Create(" Auditorium 1 ").Value);
        Assert.NotEqual(AuditoriumName.Create("Auditorium 1"), AuditoriumName.Create("Auditorium 2"));
    }

    [Fact]
    public void Seat_number_is_normalized_and_immutable()
    {
        var seat = SeatNumber.Create(" a01 ");
        Assert.Equal(seat, SeatNumber.Create("A01"));
        Assert.Equal(seat.GetHashCode(), SeatNumber.Create("A01").GetHashCode());
        Assert.NotEqual(seat, SeatNumber.Create("A02"));
        Assert.Null(typeof(SeatNumber).GetProperty(nameof(SeatNumber.Value))!.SetMethod);
        Assert.Throws<ArgumentException>(() => SeatNumber.Create("A 1"));
        Assert.Throws<ArgumentNullException>(() => SeatNumber.Create(null!));
    }

    [Fact]
    public void Ids_are_uuid7_typed_and_reject_empty_guid()
    {
        var cinema = CinemaId.New(); var auditorium = AuditoriumId.New(); var movie = MovieId.New();
        Assert.True(cinema.IsValid && auditorium.IsValid && movie.IsValid);
        Assert.Equal(7, (cinema.Value.ToByteArray()[7] >> 4) & 0x0F);
        Assert.Equal(7, (auditorium.Value.ToByteArray()[7] >> 4) & 0x0F);
        Assert.Equal(7, (movie.Value.ToByteArray()[7] >> 4) & 0x0F);
        Assert.NotEqual(cinema.Value, Guid.Empty);
        Assert.Equal(cinema, CinemaId.From(cinema.Value));
        Assert.NotEqual(cinema.Value, auditorium.Value);
        Assert.NotEqual((object)CinemaId.From(cinema.Value), AuditoriumId.From(cinema.Value));
        Assert.Throws<ArgumentException>(() => CinemaId.From(Guid.Empty));
        Assert.False(default(CinemaId).IsValid);
        Assert.False(default(AuditoriumId).IsValid);
        Assert.False(default(MovieId).IsValid);
        Assert.Throws<ArgumentException>(() => new CatalogIdEntity(default));
        Assert.Equal(cinema.Value.ToString("D"), cinema.ToString());
    }

    private sealed class CatalogIdEntity(CinemaId id) : CinemaTicket.SharedKernel.Domain.Entity<CinemaId>(id) { }
}
