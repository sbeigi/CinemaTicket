using Booking.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class BookingPhase2MigrationTests
{
    [Fact]
    public async Task Upgrade_and_rollback_preserve_the_existing_phase_one_reservation()
    {
        var fixture = new CatalogPostgresFixture();
        await fixture.InitializeAsync();
        try
        {
            await using var db = CreateContext(fixture);
            var migrations = db.Database.GetMigrations().ToArray();
            Assert.Collection(migrations,
                migration => Assert.EndsWith("_InitialBooking", migration, StringComparison.Ordinal),
                migration => Assert.EndsWith("_DurableReservationIdempotency", migration, StringComparison.Ordinal),
                migration => Assert.EndsWith("_MessagingOutboxInbox", migration, StringComparison.Ordinal),
                migration => Assert.EndsWith("_PaymentBoundConfirmation", migration, StringComparison.Ordinal),
                migration => Assert.EndsWith("_PublishedOutboxRetention", migration, StringComparison.Ordinal));

            var initial = migrations[0];
            await db.Database.MigrateAsync(initial);
            await using var connection = new NpgsqlConnection(fixture.ConnectionString);
            await connection.OpenAsync();
            var screening = Guid.NewGuid();
            var seat = Guid.NewGuid();
            var reservation = Guid.NewGuid();
            await using (var seed = new NpgsqlCommand("""
                INSERT INTO booking.screening_inventories (screening_id, layout_version, snapshot_hash, initialized_at_utc)
                VALUES (@screening, 1, decode(repeat('00', 32), 'hex'), '2026-01-01 10:00:00+00');

                INSERT INTO booking.inventory_seats (screening_id, seat_id, number, row_number, position, category, availability)
                VALUES (@screening, @seat, 'A1', 1, 1, 'Standard', 0);

                INSERT INTO booking.reservations (id, screening_id, actor_id, created_at_utc, expires_at_utc, status)
                VALUES (@reservation, @screening, 'phase-one-actor', '2026-01-01 10:00:00+00', '2026-01-01 10:05:00+00', 0);

                INSERT INTO booking.reservation_seats (screening_id, reservation_id, seat_id)
                VALUES (@screening, @reservation, @seat);

                UPDATE booking.inventory_seats SET availability = 1, current_reservation_id = @reservation
                WHERE screening_id = @screening AND seat_id = @seat;
                """, connection))
            {
                seed.Parameters.AddWithValue("screening", screening);
                seed.Parameters.AddWithValue("seat", seat);
                seed.Parameters.AddWithValue("reservation", reservation);
                await seed.ExecuteNonQueryAsync();
            }

            await using var preserved = new NpgsqlCommand("""
                SELECT count(*)
                FROM booking.reservations AS r
                JOIN booking.reservation_seats AS link ON link.screening_id = r.screening_id AND link.reservation_id = r.id
                JOIN booking.inventory_seats AS seat ON seat.screening_id = link.screening_id AND seat.seat_id = link.seat_id
                WHERE r.id = @reservation AND r.screening_id = @screening AND r.actor_id = 'phase-one-actor'
                  AND r.status = 0 AND r.created_at_utc = '2026-01-01 10:00:00+00' AND r.expires_at_utc = '2026-01-01 10:05:00+00'
                  AND seat.seat_id = @seat AND seat.availability = 1 AND seat.current_reservation_id = r.id
                """, connection);
            preserved.Parameters.AddWithValue("screening", screening);
            preserved.Parameters.AddWithValue("seat", seat);
            preserved.Parameters.AddWithValue("reservation", reservation);
            Assert.Equal(1L, await preserved.ExecuteScalarAsync());

            await db.Database.MigrateAsync();
            Assert.Equal(migrations, await db.Database.GetAppliedMigrationsAsync());
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            var principalSchemas = await db.Database.SqlQueryRaw<string>("""
                SELECT n.nspname::text AS "Value"
                FROM pg_constraint AS fk
                JOIN pg_class AS principal ON principal.oid = fk.confrelid
                JOIN pg_namespace AS n ON n.oid = principal.relnamespace
                WHERE fk.contype = 'f' AND fk.conrelid = 'booking.reservation_idempotency'::regclass
                """).ToListAsync();
            Assert.Equal("booking", Assert.Single(principalSchemas));
            await using var count = new NpgsqlCommand("SELECT count(*) FROM booking.reservation_idempotency", connection);
            Assert.Equal(0L, await count.ExecuteScalarAsync());
            Assert.Equal(1L, await preserved.ExecuteScalarAsync());

            await db.Database.MigrateAsync(initial);
            Assert.Equal(initial, Assert.Single(await db.Database.GetAppliedMigrationsAsync()));
            await using var tableExists = new NpgsqlCommand("SELECT to_regclass('booking.reservation_idempotency') IS NOT NULL", connection);
            Assert.Equal(false, await tableExists.ExecuteScalarAsync());
            Assert.Equal(1L, await preserved.ExecuteScalarAsync());

            await db.Database.MigrateAsync();
            Assert.Equal(migrations, await db.Database.GetAppliedMigrationsAsync());
            Assert.Equal(0L, await count.ExecuteScalarAsync());
            Assert.Equal(1L, await preserved.ExecuteScalarAsync());
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [Fact]
    public async Task Fresh_installation_rejects_an_incomplete_claim_at_commit()
    {
        var fixture = new CatalogPostgresFixture();
        await fixture.InitializeAsync();
        try
        {
            await using var db = CreateContext(fixture);
            await db.Database.MigrateAsync();
            await using var connection = new NpgsqlConnection(fixture.ConnectionString);
            await connection.OpenAsync();
            await using (var transaction = await connection.BeginTransactionAsync())
            {
                await using var claim = new NpgsqlCommand("""
                    INSERT INTO booking.reservation_idempotency
                        (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc)
                    VALUES ('migration-test-actor', 'Booking.Reservations.Create', 'incomplete', 1,
                            decode(repeat('00', 32), 'hex'), clock_timestamp())
                    """, connection, transaction);
                Assert.Equal(1, await claim.ExecuteNonQueryAsync());
                var failure = await Assert.ThrowsAsync<PostgresException>(() => transaction.CommitAsync());
                Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
                Assert.Equal("ck_reservation_idempotency_complete_at_commit", failure.ConstraintName);
            }
            await using var count = new NpgsqlCommand("SELECT count(*) FROM booking.reservation_idempotency", connection);
            Assert.Equal(0L, await count.ExecuteScalarAsync());
            await using var invalidKey = new NpgsqlCommand("""
                INSERT INTO booking.reservation_idempotency
                    (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc)
                VALUES ('migration-test-actor', 'Booking.Reservations.Create', 'bad,key', 1,
                        decode(repeat('00', 32), 'hex'), clock_timestamp())
                """, connection);
            var invalid = await Assert.ThrowsAsync<PostgresException>(() => invalidKey.ExecuteNonQueryAsync());
            Assert.Equal(PostgresErrorCodes.CheckViolation, invalid.SqlState);
            Assert.Equal("ck_reservation_idempotency_key", invalid.ConstraintName);
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    private static BookingDbContext CreateContext(CatalogPostgresFixture fixture) =>
        new(new DbContextOptionsBuilder<BookingDbContext>()
            .UseNpgsql(fixture.ConnectionString, postgres =>
                postgres.MigrationsHistoryTable(BookingRegistration.MigrationsHistoryTable, BookingDbContext.Schema))
            .Options);
}
