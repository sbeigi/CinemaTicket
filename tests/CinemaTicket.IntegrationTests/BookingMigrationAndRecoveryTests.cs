using Booking.Application;
using Booking.Contracts;
using Booking.Domain;
using Booking.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class BookingMigrationAndRecoveryTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Initial_booking_migration_has_its_own_history_snapshot_and_foreign_keys()
    {
        var fresh = new CatalogPostgresFixture();
        await fresh.InitializeAsync();
        try
        {
            await using var harness = new BookingPostgresTestHarness(fresh);
            await using var migrationContext = new BookingDbContext(new DbContextOptionsBuilder<BookingDbContext>()
                .UseNpgsql(fresh.ConnectionString, p => p.MigrationsHistoryTable(BookingRegistration.MigrationsHistoryTable, BookingDbContext.Schema)).Options);
            var initialMigration = Assert.Single(migrationContext.Database.GetMigrations(), x => x.EndsWith("_InitialBooking", StringComparison.Ordinal));
            await harness.MigrateAsync(initialMigration);
            await using var scope = harness.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
            Assert.Equal(initialMigration, Assert.Single(await db.Database.GetAppliedMigrationsAsync()));
            Assert.Collection(await db.Database.GetPendingMigrationsAsync(),
                id => Assert.EndsWith("_DurableReservationIdempotency", id, StringComparison.Ordinal),
                id => Assert.EndsWith("_MessagingOutboxInbox", id, StringComparison.Ordinal),
                id => Assert.EndsWith("_PaymentBoundConfirmation", id, StringComparison.Ordinal),
                id => Assert.EndsWith("_PublishedOutboxRetention", id, StringComparison.Ordinal));
            Assert.False(db.Database.HasPendingModelChanges());

            var foreignKeys = await db.Database.SqlQueryRaw<string>("""
                SELECT n.nspname::text AS "Value"
                FROM pg_constraint AS fk
                JOIN pg_class AS principal ON principal.oid = fk.confrelid
                JOIN pg_namespace AS n ON n.oid = principal.relnamespace
                WHERE fk.contype = 'f' AND fk.connamespace = 'booking'::regnamespace
                """).ToListAsync();
            Assert.Equal(5, foreignKeys.Count);
            Assert.All(foreignKeys, schema => Assert.Equal("booking", schema));

            var histories = await db.Database.SqlQueryRaw<string>("""
                SELECT table_schema::text AS "Value"
                FROM information_schema.tables
                WHERE table_name IN ('__CatalogMigrationsHistory', '__SchedulingMigrationsHistory', '__BookingMigrationsHistory')
                ORDER BY table_schema
                """).ToListAsync();
            Assert.Equal(["booking", "catalog", "scheduling"], histories);

            await db.Database.MigrateAsync("0");
            Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
            await db.Database.MigrateAsync(initialMigration);
            Assert.Equal(initialMigration, Assert.Single(await db.Database.GetAppliedMigrationsAsync()));
        }
        finally
        {
            await fresh.DisposeAsync();
        }
    }

    [Fact]
    public async Task Failed_insert_cannot_leak_into_a_later_reservation_in_the_same_scope()
    {
        await using var harness = new BookingPostgresTestHarness(fixture);
        await harness.MigrateAsync();
        var (screeningId, seatIds) = await harness.SeedSnapshotAsync(2);
        using var initialized = await harness.InitializeAsync(screeningId);
        initialized.EnsureSuccessStatusCode();

        await ExecuteAsync(fixture.ConnectionString, """
            CREATE FUNCTION booking.fail_test_reservation_link() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF EXISTS (SELECT 1 FROM booking.reservations WHERE id = NEW.reservation_id AND actor_id = 'failed-insert-test') THEN
                    RAISE EXCEPTION 'injected test failure';
                END IF;
                RETURN NEW;
            END
            $$;
            CREATE TRIGGER fail_test_reservation_link BEFORE INSERT ON booking.reservation_seats
            FOR EACH ROW EXECUTE FUNCTION booking.fail_test_reservation_link();
            """);

        try
        {
            await using var scope = harness.Services.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<IBookingStore>();
            var failure = await Assert.ThrowsAsync<DbUpdateException>(() =>
                store.ReserveAsync(screeningId, "failed-insert-test", "failed-insert", [seatIds[0]], default));
            Assert.Equal(PostgresErrorCodes.RaiseException, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
            Assert.Equal((0L, 0L), await harness.CountReservationsAsync(screeningId));

            var retry = await store.ReserveAsync(screeningId, "retry-test", "retry-test", [seatIds[1]], default);
            Assert.True(retry.IsSuccess);
            var confirmation = scope.ServiceProvider.GetRequiredService<IReservationConfirmation>();
            var confirmed = await confirmation.ConfirmAsync(retry.Value.Id, default);
            Assert.Equal(ReservationConfirmationOutcome.Confirmed, confirmed.Outcome);
            await harness.SetExpiredAtUtcAsync(retry.Value.Id, DateTimeOffset.UtcNow.AddMinutes(-1));
            Assert.Equal(ReservationConfirmationOutcome.Rejected, (await confirmation.ConfirmAsync(retry.Value.Id, default)).Outcome);
            Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screeningId));
            using var replayed = await harness.InitializeAsync(screeningId);
            replayed.EnsureSuccessStatusCode();
            var inventory = await store.GetInventoryAsync(screeningId, default);
            Assert.NotNull(inventory);
            Assert.Equal(SeatAvailability.Available, inventory.Seats.Single(x => x.SeatId == seatIds[0]).Availability);
            Assert.Equal(SeatAvailability.Booked, inventory.Seats.Single(x => x.SeatId == seatIds[1]).Availability);
        }
        finally
        {
            await ExecuteAsync(fixture.ConnectionString, """
                DROP TRIGGER fail_test_reservation_link ON booking.reservation_seats;
                DROP FUNCTION booking.fail_test_reservation_link();
                """);
        }
    }

    [Fact]
    public async Task A_short_conditional_update_rolls_back_the_already_changed_seat_and_reservation()
    {
        await using var harness = new BookingPostgresTestHarness(fixture);
        await harness.MigrateAsync();
        var (screeningId, seatIds) = await harness.SeedSnapshotAsync(2);
        using var initialized = await harness.InitializeAsync(screeningId);
        initialized.EnsureSuccessStatusCode();

        await ExecuteAsync(fixture.ConnectionString, """
            CREATE FUNCTION booking.skip_test_seat_update() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RETURN NULL;
            END
            $$;
            CREATE TRIGGER skip_test_seat_update BEFORE UPDATE ON booking.inventory_seats
            FOR EACH ROW WHEN (OLD.position = 2 AND OLD.availability = 0 AND NEW.availability = 1)
            EXECUTE FUNCTION booking.skip_test_seat_update();
            """);
        try
        {
            await using var scope = harness.Services.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<IBookingStore>();
            var result = await store.ReserveAsync(screeningId, "short-update-test", "short-update", seatIds, default);
            Assert.Equal("Booking.Seats.Unavailable", result.Error?.Code);
            Assert.Equal((0L, 0L), await harness.CountReservationsAsync(screeningId));
            var inventory = await store.GetInventoryAsync(screeningId, default);
            Assert.NotNull(inventory);
            Assert.Equal(2, inventory.Seats.Count);
            Assert.All(inventory.Seats, seat => Assert.Equal(SeatAvailability.Available, seat.Availability));
        }
        finally
        {
            await ExecuteAsync(fixture.ConnectionString, """
                DROP TRIGGER skip_test_seat_update ON booking.inventory_seats;
                DROP FUNCTION booking.skip_test_seat_update();
                """);
        }
    }

    [Fact]
    public async Task A_new_hosted_worker_recovers_after_a_failed_expiration_commit()
    {
        var fresh = new CatalogPostgresFixture();
        await fresh.InitializeAsync();
        try
        {
            await VerifyHostedRecoveryAsync(fresh);
        }
        finally
        {
            await fresh.DisposeAsync();
        }
    }

    private static async Task VerifyHostedRecoveryAsync(CatalogPostgresFixture isolated)
    {
        await using var original = new BookingPostgresTestHarness(isolated);
        await original.MigrateAsync();
        var (screeningId, seatIds) = await original.SeedSnapshotAsync(1);
        using var initialized = await original.InitializeAsync(screeningId);
        initialized.EnsureSuccessStatusCode();

        Guid reservationId;
        await using (var scope = original.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IBookingStore>();
            var hold = await store.ReserveAsync(screeningId, "worker-test", "worker-test", seatIds, default);
            Assert.True(hold.IsSuccess);
            reservationId = hold.Value.Id;
        }
        await original.SetExpiredAsync(reservationId);

        await ExecuteAsync(isolated.ConnectionString, """
            CREATE FUNCTION booking.fail_test_expiration_commit() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'injected commit failure';
            END
            $$;
            CREATE CONSTRAINT TRIGGER fail_test_expiration_commit AFTER UPDATE ON booking.reservations
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
            WHEN (NEW.status = 2 AND NEW.actor_id = 'worker-test')
            EXECUTE FUNCTION booking.fail_test_expiration_commit();
            """);
        try
        {
            await using var scope = original.Services.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IReservationExpiration>();
            var exception = await Assert.ThrowsAsync<PostgresException>(() => processor.ExpireNextAsync(default));
            Assert.Equal(PostgresErrorCodes.RaiseException, exception.SqlState);
            var store = scope.ServiceProvider.GetRequiredService<IBookingStore>();
            Assert.Equal(ReservationStatus.Held, (await store.GetReservationAsync(ReservationId.From(reservationId), "worker-test", default))?.Status);
            var inventory = await store.GetInventoryAsync(screeningId, default);
            Assert.NotNull(inventory);
            Assert.Equal(SeatAvailability.Held, Assert.Single(inventory.Seats).Availability);
        }
        finally
        {
            await ExecuteAsync(isolated.ConnectionString, """
                DROP TRIGGER fail_test_expiration_commit ON booking.reservations;
                DROP FUNCTION booking.fail_test_expiration_commit();
                """);
        }

        await using var restarted = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Catalog", isolated.ConnectionString);
            builder.UseSetting("Booking:Expiration:Enabled", "true");
            builder.UseSetting("Booking:Expiration:PollInterval", "00:00:01");
        });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var probe = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
        do
        {
            await using var scope = restarted.Services.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<IBookingStore>();
            var status = await store.GetReservationAsync(ReservationId.From(reservationId), "worker-test", timeout.Token);
            if (status?.Status == ReservationStatus.Expired)
            {
                var inventory = await store.GetInventoryAsync(screeningId, timeout.Token);
                Assert.NotNull(inventory);
                Assert.Equal(SeatAvailability.Available, Assert.Single(inventory.Seats).Availability);
                return;
            }
        }
        while (await probe.WaitForNextTickAsync(timeout.Token));

        Assert.Fail("The new host did not expire the durable hold.");
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
