using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using Catalog.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class AuditoriumPersistenceTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Cinema_and_auditorium_with_seats_round_trip_as_a_complete_aggregate()
    {
        var cinema = Cinema.Create(
            CinemaId.New(),
            CinemaName.Create("Persistence Cinema"),
            Address.Create("Iran", "Tehran", "Test Avenue"),
            DateTimeOffset.UtcNow);
        var auditorium = Auditorium.Create(
            AuditoriumId.New(),
            cinema.Id,
            AuditoriumName.Create("  Screen One  "),
            DateTimeOffset.UtcNow);
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(
        [
            new(SeatId.New(), SeatNumber.Create("  a01 "), 1, 1, SeatType.VIP),
            new(SeatId.New(), SeatNumber.Create("a02"), 1, 2, SeatType.Standard, Enabled: false),
            new(SeatId.New(), SeatNumber.Create("b01"), 2, 1, SeatType.Accessible)
        ], DateTimeOffset.UtcNow));
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.Activate());

        var auditoriumHash = auditorium.GetHashCode();
        var originalSeats = auditorium.Seats.ToDictionary(seat => seat.Id);

        await using (var write = fixture.CreateContext())
        {
            write.Cinemas.Add(cinema);
            write.Auditoriums.Add(auditorium);
            await write.SaveChangesAsync();
        }

        await using var read = fixture.CreateContext();
        var loadedCinema = await read.Cinemas.SingleAsync(value => value.Id == cinema.Id);
        var loaded = await read.Auditoriums
            .Include(value => value.Seats)
            .SingleAsync(value => value.Id == auditorium.Id);

        Assert.Equal(cinema.Id, loadedCinema.Id);
        Assert.Equal(cinema, loadedCinema);
        Assert.Empty(loadedCinema.PendingEvents);
        Assert.Equal(auditorium.Id, loaded.Id);
        Assert.Equal(cinema.Id, loaded.CinemaId);
        Assert.Equal(AuditoriumName.Create("Screen One"), loaded.Name);
        Assert.Equal(AuditoriumStatus.Active, loaded.Status);
        Assert.Equal(1, loaded.LayoutVersion);
        Assert.Equal(auditorium, loaded);
        Assert.Equal(auditoriumHash, loaded.GetHashCode());
        Assert.Equal(3, loaded.PhysicalCapacity);
        Assert.Equal(2, loaded.EnabledCapacity);
        Assert.Empty(loaded.PendingEvents);

        var seats = loaded.Seats.OrderBy(seat => seat.Row).ThenBy(seat => seat.Position).ToArray();
        Assert.Collection(seats,
            seat => AssertSeat(seat, originalSeats, "A01", 1, 1, SeatType.VIP, enabled: true),
            seat => AssertSeat(seat, originalSeats, "A02", 1, 2, SeatType.Standard, enabled: false),
            seat => AssertSeat(seat, originalSeats, "B01", 2, 1, SeatType.Accessible, enabled: true));

        var readOnlyView = Assert.IsAssignableFrom<IList<Seat>>(loaded.Seats);
        Assert.Throws<NotSupportedException>(() => readOnlyView.Clear());
        Assert.Equal(3, loaded.Seats.Count);
        Assert.Null(typeof(CatalogDbContext).GetProperty("Seats"));
    }

    [Fact]
    public async Task Auditorium_requires_an_existing_cinema_restricts_cinema_deletion_and_owns_seat_deletion()
    {
        var orphan = Auditorium.Create(
            AuditoriumId.New(),
            CinemaId.New(),
            AuditoriumName.Create("Orphan Screen"),
            DateTimeOffset.UtcNow);
        orphan.ConfigureLayout([new(SeatId.New(), SeatNumber.Create("O1"), 1, 1, SeatType.Standard)], DateTimeOffset.UtcNow);

        await using (var invalid = fixture.CreateContext())
        {
            invalid.Auditoriums.Add(orphan);
            await Assert.ThrowsAsync<DbUpdateException>(() => invalid.SaveChangesAsync());
        }

        var cinema = Cinema.Create(
            CinemaId.New(),
            CinemaName.Create("Referenced Cinema"),
            Address.Create("Iran", "Yazd", "Test Street"),
            DateTimeOffset.UtcNow);
        var auditorium = Auditorium.Create(
            AuditoriumId.New(), cinema.Id, AuditoriumName.Create("Owned Screen"), DateTimeOffset.UtcNow);
        auditorium.ConfigureLayout([new(SeatId.New(), SeatNumber.Create("S1"), 1, 1, SeatType.Standard)], DateTimeOffset.UtcNow);
        var otherCinema = Cinema.Create(
            CinemaId.New(), CinemaName.Create("Other Cinema"),
            Address.Create("Iran", "Yazd", "Other Street"), DateTimeOffset.UtcNow);
        var otherAuditorium = Auditorium.Create(
            AuditoriumId.New(), otherCinema.Id, AuditoriumName.Create("Other Screen"), DateTimeOffset.UtcNow);
        var otherSeatIds = new[] { SeatId.New(), SeatId.New() };
        otherAuditorium.ConfigureLayout(
        [
            new(otherSeatIds[0], SeatNumber.Create("O1"), 1, 1, SeatType.Standard),
            new(otherSeatIds[1], SeatNumber.Create("O2"), 1, 2, SeatType.Standard)
        ], DateTimeOffset.UtcNow);

        await using (var write = fixture.CreateContext())
        {
            write.Cinemas.Add(cinema);
            write.Cinemas.Add(otherCinema);
            write.Auditoriums.Add(auditorium);
            write.Auditoriums.Add(otherAuditorium);
            await write.SaveChangesAsync();
        }

        await using (var deleteCinema = fixture.CreateContext())
        {
            var persistedCinema = await deleteCinema.Cinemas.SingleAsync(value => value.Id == cinema.Id);
            deleteCinema.Cinemas.Remove(persistedCinema);
            await Assert.ThrowsAsync<DbUpdateException>(() => deleteCinema.SaveChangesAsync());
        }

        await using (var deleteAuditorium = fixture.CreateContext())
        {
            var persistedAuditorium = await deleteAuditorium.Auditoriums.SingleAsync(value => value.Id == auditorium.Id);
            deleteAuditorium.Auditoriums.Remove(persistedAuditorium);
            await deleteAuditorium.SaveChangesAsync();
            Assert.Equal(0, await deleteAuditorium.Set<Seat>()
                .CountAsync(seat => EF.Property<AuditoriumId>(seat, "AuditoriumId") == auditorium.Id));
            Assert.Equal(2, await deleteAuditorium.Set<Seat>()
                .CountAsync(seat => EF.Property<AuditoriumId>(seat, "AuditoriumId") == otherAuditorium.Id));
            var otherPersistedSeatIds = await deleteAuditorium.Set<Seat>()
                .Where(seat => EF.Property<AuditoriumId>(seat, "AuditoriumId") == otherAuditorium.Id)
                .Select(seat => seat.Id).ToArrayAsync();
            Assert.Equal(otherSeatIds.OrderBy(id => id.Value), otherPersistedSeatIds.OrderBy(id => id.Value));

            var stillPresentCinema = await deleteAuditorium.Cinemas.SingleAsync(value => value.Id == cinema.Id);
            deleteAuditorium.Cinemas.Remove(stillPresentCinema);
            await deleteAuditorium.SaveChangesAsync();
        }
    }

    [Fact]
    public void Auditorium_and_seat_model_uses_inherited_keys_shadow_foreign_key_and_private_collection_field()
    {
        using var dbContext = fixture.CreateContext();
        var model = dbContext.Model;
        var auditorium = model.FindEntityType(typeof(Auditorium))!;
        var cinema = model.FindEntityType(typeof(Cinema))!;
        var seat = model.FindEntityType(typeof(Seat))!;
        var auditoriumToCinema = auditorium.GetForeignKeys().Single(key => key.PrincipalEntityType == cinema);
        var seatToAuditorium = seat.GetForeignKeys().Single(key => key.PrincipalEntityType == auditorium);

        Assert.Equal("auditoriums", auditorium.GetTableName());
        Assert.Equal(CatalogDbContext.Schema, auditorium.GetSchema());
        Assert.Equal("seats", seat.GetTableName());
        Assert.Equal(CatalogDbContext.Schema, seat.GetSchema());
        Assert.Equal(ValueGenerated.Never, auditorium.FindProperty(nameof(Auditorium.Id))!.ValueGenerated);
        Assert.Equal("revision", auditorium.FindProperty(nameof(Auditorium.Revision))!.GetColumnName());
        Assert.Equal("bigint", auditorium.FindProperty(nameof(Auditorium.Revision))!.GetColumnType());
        Assert.True(auditorium.FindProperty(nameof(Auditorium.Revision))!.IsConcurrencyToken);
        Assert.False(auditorium.FindProperty(nameof(Auditorium.LayoutVersion))!.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.Never, seat.FindProperty(nameof(Seat.Id))!.ValueGenerated);
        Assert.Null(auditorium.FindProperty(nameof(Auditorium.PhysicalCapacity)));
        Assert.Null(auditorium.FindProperty(nameof(Auditorium.EnabledCapacity)));
        Assert.Null(auditorium.FindNavigation(nameof(Auditorium.PendingEvents)));
        Assert.True(seat.FindProperty("AuditoriumId")!.IsShadowProperty());
        Assert.Equal(DeleteBehavior.Restrict, auditoriumToCinema.DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, seatToAuditorium.DeleteBehavior);
        Assert.Equal("_seats", auditorium.FindNavigation(nameof(Auditorium.Seats))!.FieldInfo!.Name);
        Assert.Null(typeof(CatalogDbContext).GetProperty("Seats"));
    }

    private static void AssertSeat(
        Seat loaded,
        IReadOnlyDictionary<SeatId, Seat> originals,
        string number,
        int row,
        int position,
        SeatType type,
        bool enabled)
    {
        Assert.True(originals.TryGetValue(loaded.Id, out var original));
        Assert.Equal(original, loaded);
        Assert.Equal(original!.GetHashCode(), loaded.GetHashCode());
        Assert.Equal(number, loaded.Number.Value);
        Assert.Equal(row, loaded.Row);
        Assert.Equal(position, loaded.Position);
        Assert.Equal(type, loaded.Type);
        Assert.Equal(enabled, loaded.Enabled);
    }
}
