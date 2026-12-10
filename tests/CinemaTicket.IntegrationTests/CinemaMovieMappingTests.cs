using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.Movies;
using Catalog.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class CinemaMovieMappingTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Cinema_creation_and_address_round_trip_with_and_without_postal_code()
    {
        var now = new DateTimeOffset(2026, 12, 9, 12, 30, 0, TimeSpan.FromHours(3.5));
        var withPostalCode = Cinema.Create(
            CinemaId.New(),
            CinemaName.Create("  Central Cinema  "),
            Address.Create(" Iran ", " Tehran ", " Azadi Street ", " 12345 "),
            now);
        var withoutPostalCode = Cinema.Create(
            CinemaId.New(),
            CinemaName.Create("North Cinema"),
            Address.Create("Iran", "Tabriz", "Valiasr Street"),
            now);
        var withPostalHash = withPostalCode.GetHashCode();

        await using (var write = fixture.CreateContext())
        {
            write.Cinemas.AddRange(withPostalCode, withoutPostalCode);
            await write.SaveChangesAsync();
        }

        await using var read = fixture.CreateContext();
        var loadedWithPostal = await read.Cinemas.SingleAsync(cinema => cinema.Id == withPostalCode.Id);
        var loadedWithoutPostal = await read.Cinemas.SingleAsync(cinema => cinema.Id == withoutPostalCode.Id);

        Assert.Equal(withPostalCode.Id, loadedWithPostal.Id);
        Assert.Equal(withPostalCode, loadedWithPostal);
        Assert.Equal(withPostalHash, loadedWithPostal.GetHashCode());
        Assert.Equal(CinemaName.Create("Central Cinema"), loadedWithPostal.Name);
        Assert.Equal(Address.Create("Iran", "Tehran", "Azadi Street", "12345"), loadedWithPostal.Address);
        Assert.Equal("12345", loadedWithPostal.Address.PostalCode);
        Assert.Null(loadedWithoutPostal.Address.PostalCode);
        Assert.Empty(loadedWithPostal.PendingEvents);
        Assert.Empty(loadedWithoutPostal.PendingEvents);
        Assert.Equal(TimeSpan.Zero, loadedWithPostal.CreatedAtUtc.Offset);
        Assert.Equal(now.ToUniversalTime(), loadedWithPostal.CreatedAtUtc);
    }

    [Fact]
    public async Task Cinema_rename_and_address_replacement_persist_from_a_fresh_context()
    {
        var cinema = Cinema.Create(
            CinemaId.New(),
            CinemaName.Create("Old Name"),
            Address.Create("Iran", "Shiraz", "Old Street", "111"),
            DateTimeOffset.UtcNow);
        var originalHash = cinema.GetHashCode();

        await using (var write = fixture.CreateContext())
        {
            write.Cinemas.Add(cinema);
            await write.SaveChangesAsync();
        }

        await using (var update = fixture.CreateContext())
        {
            var loaded = await update.Cinemas.SingleAsync(value => value.Id == cinema.Id);
            loaded.Rename(CinemaName.Create("  New Name "));
            loaded.ChangeAddress(Address.Create(" Iran ", " Mashhad ", " New Street "));
            await update.SaveChangesAsync();
        }

        await using var read = fixture.CreateContext();
        var updated = await read.Cinemas.SingleAsync(value => value.Id == cinema.Id);
        Assert.Equal(cinema, updated);
        Assert.Equal(originalHash, updated.GetHashCode());
        Assert.Equal(CinemaName.Create("New Name"), updated.Name);
        Assert.Equal(Address.Create("Iran", "Mashhad", "New Street"), updated.Address);
        Assert.Null(updated.Address.PostalCode);
        Assert.Empty(updated.PendingEvents);
    }

    [Fact]
    public async Task Catalog_tables_use_catalog_owned_postgresql_columns()
    {
        await using var dbContext = fixture.CreateContext();
        await dbContext.Database.OpenConnectionAsync();
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT table_name, column_name, data_type, is_nullable, character_maximum_length
            FROM information_schema.columns
            WHERE table_schema = 'catalog' AND table_name IN ('cinemas', 'movies', 'auditoriums', 'seats');
            """;

        var columns = new Dictionary<(string Table, string Column), (string Type, bool Nullable, int? MaxLength)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            int? maxLength = await reader.IsDBNullAsync(4) ? null : reader.GetInt32(4);
            columns.Add(
                (reader.GetString(0), reader.GetString(1)),
                (reader.GetString(2), reader.GetString(3) == "YES", maxLength));
        }

        Assert.Equal(("uuid", false, (int?)null), columns[("cinemas", "id")]);
        Assert.Equal(("character varying", false, (int?)120), columns[("cinemas", "name")]);
        Assert.Equal(("character varying", false, (int?)120), columns[("cinemas", "address_country")]);
        Assert.Equal(("character varying", false, (int?)120), columns[("cinemas", "address_city")]);
        Assert.Equal(("character varying", false, (int?)240), columns[("cinemas", "address_street")]);
        Assert.Equal(("text", true, (int?)null), columns[("cinemas", "address_postal_code")]);
        Assert.Equal(("integer", false, (int?)null), columns[("cinemas", "status")]);
        Assert.Equal(("timestamp with time zone", false, (int?)null), columns[("cinemas", "created_at_utc")]);
        Assert.Equal(("uuid", false, (int?)null), columns[("movies", "id")]);
        Assert.Equal(("interval", false, (int?)null), columns[("movies", "duration")]);
        Assert.Equal(("integer", false, (int?)null), columns[("movies", "status")]);
        Assert.Equal(("text", true, (int?)null), columns[("movies", "description")]);
        Assert.Equal(("uuid", false, (int?)null), columns[("auditoriums", "id")]);
        Assert.Equal(("uuid", false, (int?)null), columns[("auditoriums", "cinema_id")]);
        Assert.Equal(("character varying", false, (int?)80), columns[("auditoriums", "name")]);
        Assert.Equal(("integer", false, (int?)null), columns[("auditoriums", "status")]);
        Assert.Equal(("integer", false, (int?)null), columns[("auditoriums", "layout_version")]);
        Assert.Equal(("uuid", false, (int?)null), columns[("seats", "id")]);
        Assert.Equal(("uuid", false, (int?)null), columns[("seats", "auditorium_id")]);
        Assert.Equal(("character varying", false, (int?)8), columns[("seats", "number")]);
        Assert.Equal(("integer", false, (int?)null), columns[("seats", "row_number")]);
        Assert.Equal(("integer", false, (int?)null), columns[("seats", "seat_position")]);
        Assert.Equal(("integer", false, (int?)null), columns[("seats", "seat_type")]);
        Assert.Equal(("boolean", false, (int?)null), columns[("seats", "enabled")]);
    }

    [Fact]
    public async Task Movie_creation_metadata_duration_and_lifecycle_round_trip()
    {
        var movie = Movie.Create(
            MovieId.New(),
            "  A New Story  ",
            TimeSpan.FromMinutes(127),
            "  PG-13  ",
            "  Original description  ",
            DateTimeOffset.UtcNow);
        var originalHash = movie.GetHashCode();

        await using (var write = fixture.CreateContext())
        {
            write.Movies.Add(movie);
            await write.SaveChangesAsync();
        }

        await using (var update = fixture.CreateContext())
        {
            var loaded = await update.Movies.SingleAsync(value => value.Id == movie.Id);
            Assert.Equal(movie, loaded);
            Assert.Equal(originalHash, loaded.GetHashCode());
            Assert.Empty(loaded.PendingEvents);

            loaded.Rename("  A Revised Story  ");
            loaded.UpdateDuration(TimeSpan.FromMinutes(139));
            loaded.UpdateMetadata("  R  ", "  Revised description  ");
            Assert.Equal(MovieOutcome.Changed, loaded.Activate());
            await update.SaveChangesAsync();
        }

        await using (var archive = fixture.CreateContext())
        {
            var active = await archive.Movies.SingleAsync(value => value.Id == movie.Id);
            Assert.Equal(MovieStatus.Active, active.Status);
            Assert.Empty(active.PendingEvents);
            Assert.Equal(MovieOutcome.Changed, active.Archive(DateTimeOffset.UtcNow));
            await archive.SaveChangesAsync();
        }

        await using var read = fixture.CreateContext();
        var persisted = await read.Movies.SingleAsync(value => value.Id == movie.Id);
        Assert.Equal(movie.Id, persisted.Id);
        Assert.Equal(movie, persisted);
        Assert.Equal(originalHash, persisted.GetHashCode());
        Assert.Equal("A Revised Story", persisted.Title);
        Assert.Equal(TimeSpan.FromMinutes(139), persisted.Duration);
        Assert.Equal("R", persisted.Classification);
        Assert.Equal("Revised description", persisted.Description);
        Assert.Equal(MovieStatus.Archived, persisted.Status);
        Assert.Empty(persisted.PendingEvents);
    }
}
