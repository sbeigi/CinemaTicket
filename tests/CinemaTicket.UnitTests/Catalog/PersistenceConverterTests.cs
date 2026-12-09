using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using Catalog.Infrastructure.Persistence.Converters;
using Xunit;

namespace CinemaTicket.UnitTests.Catalog;

public sealed class PersistenceConverterTests
{
    [Fact]
    public void Identifier_converters_round_trip_all_catalog_ids_as_guids()
    {
        var cinema = CinemaId.New();
        var auditorium = AuditoriumId.New();
        var movie = MovieId.New();
        var seat = SeatId.New();

        AssertRoundTrip(new CinemaIdConverter(), cinema);
        AssertRoundTrip(new AuditoriumIdConverter(), auditorium);
        AssertRoundTrip(new MovieIdConverter(), movie);
        AssertRoundTrip(new SeatIdConverter(), seat);
    }

    [Fact]
    public void Identifier_converters_reject_empty_guids_read_from_storage()
    {
        Assert.Throws<ArgumentException>(() => new CinemaIdConverter().ConvertFromProvider(Guid.Empty));
        Assert.Throws<ArgumentException>(() => new AuditoriumIdConverter().ConvertFromProvider(Guid.Empty));
        Assert.Throws<ArgumentException>(() => new MovieIdConverter().ConvertFromProvider(Guid.Empty));
        Assert.Throws<ArgumentException>(() => new SeatIdConverter().ConvertFromProvider(Guid.Empty));
    }

    [Fact]
    public void Identifier_converters_use_guid_provider_types()
    {
        Assert.Equal(typeof(Guid), new CinemaIdConverter().ProviderClrType);
        Assert.Equal(typeof(Guid), new AuditoriumIdConverter().ProviderClrType);
        Assert.Equal(typeof(Guid), new MovieIdConverter().ProviderClrType);
        Assert.Equal(typeof(Guid), new SeatIdConverter().ProviderClrType);
    }

    [Fact]
    public void Name_and_seat_number_converters_round_trip_normalized_values_and_record_equality()
    {
        var cinema = CinemaName.Create("  Central Cinema  ");
        var auditorium = AuditoriumName.Create("  Screen One  ");
        var seat = SeatNumber.Create("  a01  ");

        Assert.Equal("Central Cinema", new CinemaNameConverter().ConvertToProvider(cinema));
        Assert.Equal("Screen One", new AuditoriumNameConverter().ConvertToProvider(auditorium));
        Assert.Equal("A01", new SeatNumberConverter().ConvertToProvider(seat));

        Assert.Equal(cinema, new CinemaNameConverter().ConvertFromProvider(" Central Cinema "));
        Assert.Equal(auditorium, new AuditoriumNameConverter().ConvertFromProvider(" Screen One "));
        Assert.Equal(seat, new SeatNumberConverter().ConvertFromProvider(" a01 "));
        Assert.Equal(CinemaName.Create("Central Cinema"), cinema);
        Assert.Equal(AuditoriumName.Create("Screen One"), auditorium);
        Assert.Equal(SeatNumber.Create("A01"), seat);
    }

    [Fact]
    public void Name_and_seat_number_converters_use_string_provider_types()
    {
        Assert.Equal(typeof(string), new CinemaNameConverter().ProviderClrType);
        Assert.Equal(typeof(string), new AuditoriumNameConverter().ProviderClrType);
        Assert.Equal(typeof(string), new SeatNumberConverter().ProviderClrType);
    }

    [Fact]
    public void Name_and_seat_number_converters_reject_invalid_stored_values()
    {
        Assert.Throws<ArgumentException>(() => new CinemaNameConverter().ConvertFromProvider("   "));
        Assert.Throws<ArgumentException>(() => new CinemaNameConverter().ConvertFromProvider(new string('x', 121)));
        Assert.Throws<ArgumentException>(() => new AuditoriumNameConverter().ConvertFromProvider(new string('x', 81)));
        Assert.Throws<ArgumentException>(() => new SeatNumberConverter().ConvertFromProvider("A 1"));
        Assert.Throws<ArgumentException>(() => new SeatNumberConverter().ConvertFromProvider(new string('x', 9)));
    }

    private static void AssertRoundTrip<TModel>(Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TModel, Guid> converter, TModel model)
    {
        var provider = converter.ConvertToProvider(model);
        var restored = converter.ConvertFromProvider(provider);

        Assert.Equal(typeof(Guid), converter.ProviderClrType);
        Assert.Equal(model, restored);
    }
}
