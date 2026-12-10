using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.Movies;
using Catalog.Domain.ValueObjects;
using Catalog.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class CatalogMigrationTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Initial_migration_history_is_catalog_owned_and_reapplying_is_safe()
    {
        await using var db = fixture.CreateContext();
        var migration = Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.EndsWith("_InitialCatalog", migration, StringComparison.Ordinal);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());

        await db.Database.MigrateAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT table_schema, table_name
            FROM information_schema.tables
            WHERE table_schema = 'catalog' AND table_name = '__CatalogMigrationsHistory';
            """;
        if (db.Database.GetDbConnection().State != System.Data.ConnectionState.Open)
            await db.Database.OpenConnectionAsync();
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("catalog", reader.GetString(0));
        Assert.Equal("__CatalogMigrationsHistory", reader.GetString(1));
        Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task Initial_migration_can_be_rolled_back_and_reapplied_in_the_disposable_database()
    {
        await using var db = fixture.CreateContext();
        await db.Database.MigrateAsync("0");
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());

        await db.Database.MigrateAsync();
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Database_contains_expected_unique_and_check_constraints()
    {
        await using var db = fixture.CreateContext();
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT conname, contype::text, condeferrable, condeferred
            FROM pg_constraint
            WHERE connamespace = 'catalog'::regnamespace
            ORDER BY conname;
            """;
        var constraints = new Dictionary<string, (string Type, bool Deferrable, bool InitiallyDeferred)>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                constraints.Add(reader.GetString(0), (reader.GetString(1), reader.GetBoolean(2), reader.GetBoolean(3)));
        }

        Assert.Equal(("u", true, true), constraints["uq_seats_auditorium_number"]);
        Assert.Equal(("u", true, true), constraints["uq_seats_auditorium_row_position"]);
        Assert.Contains("ck_auditoriums_layout_version_nonnegative", constraints.Keys);
        Assert.Contains("ck_auditoriums_revision_nonnegative", constraints.Keys);
        Assert.Contains("ck_movies_duration_positive", constraints.Keys);
        Assert.Contains("ck_seats_row_positive", constraints.Keys);
        Assert.Contains("ck_seats_position_positive", constraints.Keys);
        Assert.Contains("ck_cinemas_status_valid", constraints.Keys);
        Assert.Contains("ck_auditoriums_status_valid", constraints.Keys);
        Assert.Contains("ck_seats_type_valid", constraints.Keys);
        Assert.Contains("ck_movies_status_valid", constraints.Keys);

        command.CommandText = "SELECT indexname FROM pg_indexes WHERE schemaname = 'catalog';";
        var indexNames = new List<string>();
        await using var indexReader = await command.ExecuteReaderAsync();
        while (await indexReader.ReadAsync()) indexNames.Add(indexReader.GetString(0));
        Assert.Contains("ux_auditoriums_cinema_id_name", indexNames);
    }

    [Fact]
    public async Task Retained_seats_can_swap_numbers_and_positions_under_deferred_constraints()
    {
        var graph = await CreateGraphAsync();
        await using (var db = fixture.CreateContext())
        {
            var auditorium = await db.Auditoriums.Include(value => value.Seats)
                .SingleAsync(value => value.Id == graph.AuditoriumId);
            var first = auditorium.Seats.Single(seat => seat.Id == graph.FirstId);
            var second = auditorium.Seats.Single(seat => seat.Id == graph.SecondId);
            Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(
            [
                new(first.Id, second.Number, second.Row, second.Position, first.Type, first.Enabled),
                new(second.Id, first.Number, first.Row, first.Position, second.Type, second.Enabled)
            ], DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        await using var verify = fixture.CreateContext();
        var loaded = await verify.Auditoriums.Include(value => value.Seats)
            .SingleAsync(value => value.Id == graph.AuditoriumId);
        Assert.Equal("B1", loaded.Seats.Single(seat => seat.Id == graph.FirstId).Number.Value);
        Assert.Equal((1, 2), (loaded.Seats.Single(seat => seat.Id == graph.FirstId).Row, loaded.Seats.Single(seat => seat.Id == graph.FirstId).Position));
        Assert.Equal("A1", loaded.Seats.Single(seat => seat.Id == graph.SecondId).Number.Value);
        Assert.Equal((1, 1), (loaded.Seats.Single(seat => seat.Id == graph.SecondId).Row, loaded.Seats.Single(seat => seat.Id == graph.SecondId).Position));
    }

    [Theory]
    [InlineData("number")]
    [InlineData("position")]
    public async Task Invalid_final_seat_unique_value_rolls_back_and_preserves_original_layout(string attribute)
    {
        var graph = await CreateGraphAsync();
        await using (var connection = new NpgsqlConnection(fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            var column = attribute == "number" ? "number" : "seat_position";
            var commandText = attribute == "number"
                ? "UPDATE catalog.seats SET number = 'B1' WHERE id = @seat_id"
                : "UPDATE catalog.seats SET row_number = 1, seat_position = 2 WHERE id = @seat_id";
            await using var command = new NpgsqlCommand(commandText, connection, transaction);
            command.Parameters.AddWithValue("seat_id", graph.FirstId.Value);
            await command.ExecuteNonQueryAsync();

            var exception = await Assert.ThrowsAsync<PostgresException>(() => transaction.CommitAsync());
            Assert.Equal("23505", exception.SqlState);
        }

        await using var verify = fixture.CreateContext();
        var auditorium = await verify.Auditoriums.Include(value => value.Seats)
            .SingleAsync(value => value.Id == graph.AuditoriumId);
        Assert.Equal("A1", auditorium.Seats.Single(seat => seat.Id == graph.FirstId).Number.Value);
        Assert.Equal((1, 1), (auditorium.Seats.Single(seat => seat.Id == graph.FirstId).Row, auditorium.Seats.Single(seat => seat.Id == graph.FirstId).Position));
        Assert.Equal("B1", auditorium.Seats.Single(seat => seat.Id == graph.SecondId).Number.Value);
        Assert.Equal((1, 2), (auditorium.Seats.Single(seat => seat.Id == graph.SecondId).Row, auditorium.Seats.Single(seat => seat.Id == graph.SecondId).Position));
    }

    [Fact]
    public async Task Auditorium_name_uniqueness_uses_normalized_value_equality_within_cinema()
    {
        var cinema = Cinema.Create(CinemaId.New(), CinemaName.Create("Unique Hall Cinema"),
            Address.Create("Iran", "Tehran", "Test Road"), DateTimeOffset.UtcNow);
        var first = Auditorium.Create(AuditoriumId.New(), cinema.Id, AuditoriumName.Create("Hall A"), DateTimeOffset.UtcNow);
        var duplicate = Auditorium.Create(AuditoriumId.New(), cinema.Id, AuditoriumName.Create("  Hall A  "), DateTimeOffset.UtcNow);
        await using (var write = fixture.CreateContext())
        {
            write.Cinemas.Add(cinema);
            write.Auditoriums.Add(first);
            await write.SaveChangesAsync();
        }

        await using (var writeDuplicate = fixture.CreateContext())
        {
            writeDuplicate.Auditoriums.Add(duplicate);
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => writeDuplicate.SaveChangesAsync());
            Assert.Contains("ux_auditoriums_cinema_id_name", exception.InnerException?.Message ?? "", StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Check_constraints_reject_invalid_seat_coordinates_movie_duration_and_enum_values()
    {
        var graph = await CreateGraphAsync();
        await AssertConstraintViolationAsync("UPDATE catalog.seats SET row_number = 0 WHERE id = @id", graph.FirstId.Value);
        await AssertConstraintViolationAsync("UPDATE catalog.seats SET seat_position = 0 WHERE id = @id", graph.FirstId.Value);
        await AssertConstraintViolationAsync("UPDATE catalog.seats SET seat_type = 99 WHERE id = @id", graph.FirstId.Value);
        await AssertConstraintViolationAsync("UPDATE catalog.cinemas SET status = 99 WHERE id = @id", graph.CinemaId.Value);
        await AssertConstraintViolationAsync("UPDATE catalog.auditoriums SET status = 99 WHERE id = @id", graph.AuditoriumId.Value);
        await AssertConstraintViolationAsync("UPDATE catalog.auditoriums SET layout_version = -1 WHERE id = @id", graph.AuditoriumId.Value);
        await AssertConstraintViolationAsync("UPDATE catalog.auditoriums SET revision = -1 WHERE id = @id", graph.AuditoriumId.Value);

        var movie = Movie.Create(MovieId.New(), "Constraint Movie", TimeSpan.FromMinutes(90), "PG", null, DateTimeOffset.UtcNow);
        await using (var movieContext = fixture.CreateContext())
        {
            movieContext.Movies.Add(movie);
            await movieContext.SaveChangesAsync();
        }
        await AssertConstraintViolationAsync("UPDATE catalog.movies SET duration = INTERVAL '0' WHERE id = @id", movie.Id.Value);
        await AssertConstraintViolationAsync("UPDATE catalog.movies SET status = 99 WHERE id = @id", movie.Id.Value);
    }

    private async Task AssertConstraintViolationAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        var exception = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal("23514", exception.SqlState);
    }

    private async Task<Graph> CreateGraphAsync()
    {
        var cinema = Cinema.Create(CinemaId.New(), CinemaName.Create("Migration Test Cinema"),
            Address.Create("Iran", "Tehran", "Migration Road"), DateTimeOffset.UtcNow);
        var auditorium = Auditorium.Create(AuditoriumId.New(), cinema.Id, AuditoriumName.Create("Migration Hall"), DateTimeOffset.UtcNow);
        var first = new SeatSpecification(SeatId.New(), SeatNumber.Create("A1"), 1, 1, SeatType.Standard);
        var second = new SeatSpecification(SeatId.New(), SeatNumber.Create("B1"), 1, 2, SeatType.VIP);
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout([first, second], DateTimeOffset.UtcNow));
        await using var db = fixture.CreateContext();
        db.Cinemas.Add(cinema);
        db.Auditoriums.Add(auditorium);
        await db.SaveChangesAsync();
        return new Graph(cinema.Id, auditorium.Id, first.Id, second.Id);
    }

    private sealed record Graph(CinemaId CinemaId, AuditoriumId AuditoriumId, SeatId FirstId, SeatId SecondId);
}
