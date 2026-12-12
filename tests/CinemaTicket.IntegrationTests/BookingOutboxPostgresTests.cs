using System.Data.Common;
using System.Net.Http.Json;
using Booking.Application;
using Booking.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scheduling.Infrastructure;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class BookingOutboxPostgresTests
{
    [Fact]
    public async Task Phase_two_booking_data_survives_messaging_upgrade_and_schema_constraints_are_present()
    {
        await using var isolated = await CreateIsolatedDatabaseAsync();
        await using var harness = new BookingPostgresTestHarness(isolated);
        await using var scheduling = new SchedulingDbContext(new DbContextOptionsBuilder<SchedulingDbContext>()
            .UseNpgsql(isolated.ConnectionString, pg => pg.MigrationsHistoryTable(SchedulingRegistration.MigrationsHistoryTable, SchedulingDbContext.Schema)).Options);
        var initialScheduling = scheduling.Database.GetMigrations().Single(id => id.EndsWith("_InitialScheduling", StringComparison.Ordinal));
        await scheduling.Database.MigrateAsync(initialScheduling);
        var schedulingScreening = Guid.NewGuid();
        await using (var schedulingConnection = new NpgsqlConnection(isolated.ConnectionString))
        {
            await schedulingConnection.OpenAsync();
            await using var seedScheduling = new NpgsqlCommand("""
                INSERT INTO scheduling.screenings (id, cinema_id, auditorium_id, movie_id, starts_at_utc, layout_version)
                VALUES (@screening, gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), clock_timestamp(), 1);
                INSERT INTO scheduling.screening_seats (screening_id, seat_id, number, row_number, position, category)
                VALUES (@screening, gen_random_uuid(), 'A1', 1, 1, 'Standard');
                """, schedulingConnection);
            seedScheduling.Parameters.AddWithValue("screening", schedulingScreening);
            await seedScheduling.ExecuteNonQueryAsync();
        }
        await using (var context = CreateBookingContext(isolated))
        {
            var phaseTwo = context.Database.GetMigrations().Single(id => id.EndsWith("_DurableReservationIdempotency", StringComparison.Ordinal));
            await harness.MigrateAsync(phaseTwo);
            await scheduling.Database.MigrateAsync();
            var screeningId = Guid.NewGuid();
            var seatId = Guid.NewGuid();
            var reservationId = Guid.NewGuid();
            await using var connection = new NpgsqlConnection(isolated.ConnectionString);
            await connection.OpenAsync();
            await using var seed = new NpgsqlCommand("""
                INSERT INTO booking.screening_inventories (screening_id, layout_version, snapshot_hash, initialized_at_utc)
                VALUES (@screening, 1, decode(repeat('00', 32), 'hex'), clock_timestamp());
                INSERT INTO booking.inventory_seats (screening_id, seat_id, number, row_number, position, category, availability)
                VALUES (@screening, @seat, 'A1', 1, 1, 'Standard', 0);
                INSERT INTO booking.reservations (id, screening_id, actor_id, created_at_utc, expires_at_utc, status)
                VALUES (@reservation, @screening, 'phase-two-actor', clock_timestamp(), clock_timestamp() + interval '5 minutes', 0);
                INSERT INTO booking.reservation_seats (screening_id, reservation_id, seat_id)
                VALUES (@screening, @reservation, @seat);
                UPDATE booking.inventory_seats SET availability = 1, current_reservation_id = @reservation
                WHERE screening_id = @screening AND seat_id = @seat;
                INSERT INTO booking.reservation_idempotency
                    (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc,
                     completed_at_utc, reservation_id, screening_id, seat_ids, original_created_at_utc, original_expires_at_utc)
                VALUES ('phase-two-actor', 'Booking.Reservations.Create', 'phase-two-key', 1, @fingerprint,
                        clock_timestamp(), clock_timestamp(), @reservation, @screening, ARRAY[@seat]::uuid[],
                        clock_timestamp() - interval '1 minute', clock_timestamp() + interval '4 minutes');
                """, connection);
            seed.Parameters.AddWithValue("screening", screeningId);
            seed.Parameters.AddWithValue("seat", seatId);
            seed.Parameters.AddWithValue("reservation", reservationId);
            seed.Parameters.AddWithValue("fingerprint", Booking.Application.ReservationIdempotency.ComputeFingerprint(screeningId, [seatId]));
            await seed.ExecuteNonQueryAsync();

            await harness.MigrateAsync();
            Assert.False(context.Database.HasPendingModelChanges());
            Assert.Empty(await context.Database.GetPendingMigrationsAsync());
            await using var verify = new NpgsqlCommand("""
                SELECT count(*) FROM booking.reservations r
                JOIN booking.reservation_seats rs ON rs.screening_id = r.screening_id AND rs.reservation_id = r.id
                JOIN booking.inventory_seats s ON s.screening_id = rs.screening_id AND s.seat_id = rs.seat_id
                WHERE r.id = @reservation AND r.status = 0 AND s.availability = 1 AND s.current_reservation_id = r.id
                """, connection);
            verify.Parameters.AddWithValue("reservation", reservationId);
            Assert.Equal(1L, await verify.ExecuteScalarAsync());

            var replayClient = harness.Client;
            using var replayRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/booking/screenings/{screeningId}/reservations")
            {
                Content = JsonContent.Create(new { seatIds = new[] { seatId } })
            };
            replayRequest.Headers.Add("X-Actor-Id", "phase-two-actor");
            replayRequest.Headers.Add("Idempotency-Key", "phase-two-key");
            using var replayResponse = await replayClient.SendAsync(replayRequest);
            Assert.True(replayResponse.IsSuccessStatusCode);
            var replay = await replayResponse.Content.ReadFromJsonAsync<ReservationResponse>();
            Assert.Equal(reservationId, replay!.Id);
            Assert.Equal(0L, await CountOutboxAsync(isolated.ConnectionString, "Booking.ReservationCreated"));

            await using var schema = new NpgsqlCommand("""
                SELECT
                    to_regclass('booking.inbox_messages') IS NOT NULL AND
                    to_regclass('booking.outbox_messages') IS NOT NULL AND
                    EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_inbox_messages_contract_version') AND
                    EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_inbox_messages_fingerprint') AND
                    EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_outbox_counters') AND
                    EXISTS (SELECT 1 FROM pg_indexes WHERE schemaname = 'booking' AND indexname = 'ix_outbox_pending') AND
                    EXISTS (SELECT 1 FROM pg_indexes WHERE schemaname = 'booking' AND indexname = 'ix_outbox_processing') AND
                    EXISTS (SELECT 1 FROM pg_indexes WHERE schemaname = 'booking' AND indexname = 'ix_reservation_idempotency_retention')
                """, connection);
            Assert.True((bool)(await schema.ExecuteScalarAsync())!);
            Assert.False(scheduling.Database.HasPendingModelChanges());
            await using var schedulingData = new NpgsqlCommand("""
                SELECT EXISTS (
                    SELECT 1 FROM scheduling.screenings screen
                    JOIN scheduling.screening_seats seat ON seat.screening_id = screen.id
                    WHERE screen.id = @screening AND screen.layout_version = 1 AND seat.number = 'A1')
                AND NOT EXISTS (SELECT 1 FROM scheduling.outbox_messages)
                AND EXISTS (SELECT 1 FROM pg_indexes WHERE schemaname = 'scheduling' AND indexname = 'ix_outbox_pending')
                AND EXISTS (SELECT 1 FROM pg_indexes WHERE schemaname = 'scheduling' AND indexname = 'ix_outbox_processing')
                """, connection);
            schedulingData.Parameters.AddWithValue("screening", schedulingScreening);
            Assert.True((bool)(await schedulingData.ExecuteScalarAsync())!);
        }
    }

    [Fact]
    public async Task Reservation_replay_emits_one_event_and_expiration_emits_one_event()
    {
        await using var isolated = await CreateIsolatedDatabaseAsync();
        await using var harness = new BookingPostgresTestHarness(isolated);
        await harness.MigrateAsync();
        var (screeningId, seatIds) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screeningId)) Assert.True(initialized.IsSuccessStatusCode);

        using var first = await harness.ReserveAsync(screeningId, "outbox-actor", "same-key", seatIds);
        using var replay = await harness.ReserveAsync(screeningId, "outbox-actor", "same-key", seatIds);
        Assert.Equal(System.Net.HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(first.StatusCode, replay.StatusCode);
        var firstBody = await first.Content.ReadFromJsonAsync<ReservationResponse>();
        var replayBody = await replay.Content.ReadFromJsonAsync<ReservationResponse>();
        Assert.NotNull(firstBody);
        Assert.Equal(firstBody.Id, replayBody!.Id);
        Assert.Equal(1L, await CountOutboxAsync(isolated.ConnectionString, "Booking.ReservationCreated"));

        await harness.SetExpiredAsync(firstBody.Id);
        await using (var scope = harness.Services.CreateAsyncScope())
        {
            var expiration = scope.ServiceProvider.GetRequiredService<IReservationExpiration>();
            Assert.True(await expiration.ExpireNextAsync(default));
        }
        Assert.Equal(1L, await CountOutboxAsync(isolated.ConnectionString, "Booking.ReservationExpired"));
    }

    [Fact]
    public async Task Outbox_insert_failure_rolls_back_reservation_and_idempotency_claim()
    {
        await using var isolated = await CreateIsolatedDatabaseAsync();
        await using var harness = new BookingPostgresTestHarness(isolated, new FailBookingOutboxInsertInterceptor());
        await harness.MigrateAsync();
        var (screeningId, seatIds) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screeningId)) Assert.True(initialized.IsSuccessStatusCode);

        using var response = await harness.ReserveAsync(screeningId, "rollback-actor", "rollback-key", seatIds);
        Assert.Equal(System.Net.HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal((0L, 0L), await harness.CountReservationsAsync(screeningId));
        Assert.Equal(0L, await CountIdempotencyClaimsAsync(isolated.ConnectionString));
        Assert.Equal(0L, await CountOutboxAsync(isolated.ConnectionString, "Booking.ReservationCreated"));
    }

    [Fact]
    public async Task Failed_outbox_save_clears_the_context_before_a_later_same_scope_success()
    {
        var interceptor = new FailBookingOutboxInsertInterceptor();
        await using var isolated = await CreateIsolatedDatabaseAsync();
        await using var harness = new BookingPostgresTestHarness(isolated, interceptor);
        await harness.MigrateAsync();
        var (screeningId, seatIds) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screeningId)) Assert.True(initialized.IsSuccessStatusCode);

        await using var scope = harness.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IBookingStore>();
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => store.ReserveAsync(screeningId, "same-scope-actor", "same-key", seatIds, default));
        Assert.IsType<InvalidOperationException>(failure.InnerException);
        var retried = await store.ReserveAsync(screeningId, "same-scope-actor", "same-key", seatIds, default);
        Assert.True(retried.IsSuccess);
        Assert.Equal(1L, await CountOutboxAsync(isolated.ConnectionString, "Booking.ReservationCreated"));
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screeningId));
    }

    [Fact]
    public async Task Expiration_outbox_failure_rolls_back_seat_release_then_retries_atomically()
    {
        var interceptor = new FailBookingOutboxInsertInterceptor(failImmediately: false);
        await using var isolated = await CreateIsolatedDatabaseAsync();
        await using var harness = new BookingPostgresTestHarness(isolated, interceptor);
        await harness.MigrateAsync();
        var (screeningId, seatIds) = await harness.SeedSnapshotAsync(1);
        using var initialization = await harness.InitializeAsync(screeningId);
        Assert.True(initialization.IsSuccessStatusCode);
        using var reserved = await harness.ReserveAsync(screeningId, "expiry-atomicity", "expiry-original", seatIds);
        Assert.Equal(System.Net.HttpStatusCode.Created, reserved.StatusCode);
        var reservation = await reserved.Content.ReadFromJsonAsync<ReservationResponse>();
        Assert.NotNull(reservation);
        await harness.SetExpiredAsync(reservation.Id);

        interceptor.Arm();
        await using var scope = harness.Services.CreateAsyncScope();
        var expiration = scope.ServiceProvider.GetRequiredService<IReservationExpiration>();
        await Assert.ThrowsAsync<DbUpdateException>(() => expiration.ExpireNextAsync(default));
        Assert.Equal(0L, await CountOutboxAsync(isolated.ConnectionString, "Booking.ReservationExpired"));
        await using var connection = new NpgsqlConnection(isolated.ConnectionString);
        await connection.OpenAsync();
        await using var held = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM booking.reservations reservation
                JOIN booking.inventory_seats seat ON seat.current_reservation_id = reservation.id
                WHERE reservation.id = @reservation AND reservation.status = 0 AND seat.availability = 1)
            """, connection);
        held.Parameters.AddWithValue("reservation", reservation.Id);
        Assert.True((bool)(await held.ExecuteScalarAsync())!);

        Assert.True(await expiration.ExpireNextAsync(default));
        Assert.False((bool)(await held.ExecuteScalarAsync())!);
        Assert.Equal(1L, await CountOutboxAsync(isolated.ConnectionString, "Booking.ReservationExpired"));
    }

    private static async Task<long> CountOutboxAsync(string connectionString, string eventType)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM booking.outbox_messages WHERE event_type = @event", connection);
        command.Parameters.AddWithValue("event", eventType);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<long> CountIdempotencyClaimsAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM booking.reservation_idempotency WHERE actor_id = 'rollback-actor'", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private sealed record ReservationResponse(Guid Id);

    private static async Task<CatalogPostgresFixture> CreateIsolatedDatabaseAsync()
    {
        var isolated = new CatalogPostgresFixture(Environment.GetEnvironmentVariable("CINEMATICKET_TEST_CONNECTION_STRING"));
        await isolated.InitializeAsync();
        return isolated;
    }

    private static BookingDbContext CreateBookingContext(CatalogPostgresFixture isolated) => new(new DbContextOptionsBuilder<BookingDbContext>()
        .UseNpgsql(isolated.ConnectionString, postgres => postgres.MigrationsHistoryTable(BookingRegistration.MigrationsHistoryTable, BookingDbContext.Schema))
        .Options);

    private sealed class FailBookingOutboxInsertInterceptor(bool failImmediately = true) : DbCommandInterceptor
    {
        private int _failurePending = failImmediately ? 1 : 0;

        public void Arm() => Interlocked.Exchange(ref _failurePending, 1);

        private void FailOnce(DbCommand command)
        {
            if (command.CommandText.Contains("INSERT INTO booking.outbox_messages", StringComparison.OrdinalIgnoreCase) &&
                Interlocked.Exchange(ref _failurePending, 0) == 1)
                throw new InvalidOperationException("Injected outbox persistence failure.");
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            FailOnce(command);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            FailOnce(command);
            return ValueTask.FromResult(result);
        }
    }
}
