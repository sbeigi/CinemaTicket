using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Booking.Application;
using Booking.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class BookingIdempotencyPostgresTests(CatalogPostgresFixture database)
{
    private async Task<BookingPostgresTestHarness> CreateHarnessAsync(IInterceptor? interceptor = null)
    {
        var harness = new BookingPostgresTestHarness(database, interceptor);
        await harness.MigrateAsync();
        return harness;
    }

    [Fact]
    public async Task A_sequential_replay_preserves_the_original_creation_response_and_location()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        const string key = "sequential-replay";

        using var first = await harness.ReserveAsync(screening, "idem-a", key, seats);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var originalBody = await first.Content.ReadAsStringAsync();
        var original = await first.Content.ReadFromJsonAsync<Booking.Application.ReservationDto>();
        var originalLocation = first.Headers.Location;

        using var replay = await harness.ReserveAsync(screening, "idem-a", key, seats);
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(originalLocation, replay.Headers.Location);
        Assert.Equal(originalBody, await replay.Content.ReadAsStringAsync());
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
        Assert.Equal(1L, await CountIdempotencyRowsAsync(harness, "idem-a", ReservationIdempotency.Operation, key));
        Assert.Equal(original!.Id, (await replay.Content.ReadFromJsonAsync<Booking.Application.ReservationDto>())!.Id);
    }

    [Fact]
    public async Task B_concurrent_identical_requests_wait_for_one_claim_and_replay_one_commit()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        const string actor = "idem-concurrent";
        const string key = "concurrent-key";
        await using var blocker = await InsertUncommittedClaimAsync(harness, actor, key, screening, seats);
        var requests = Enumerable.Range(0, 12).Select(_ => harness.ReserveAsync(screening, actor, key, seats)).ToArray();
        await WaitForIdempotencyLockWaitersAsync(harness, blocker.Connection.ProcessID, 12);
        await blocker.RollbackAsync();

        var responses = await Task.WhenAll(requests);
        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
            var results = await Task.WhenAll(responses.Select(response => response.Content.ReadFromJsonAsync<Booking.Application.ReservationDto>()));
            Assert.Single(results.Select(result => result!.Id).Distinct());
            Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
            Assert.Equal(1L, await CountIdempotencyRowsAsync(harness, actor, ReservationIdempotency.Operation, key));
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
    }

    [Fact]
    public async Task Concurrent_key_lock_timeout_returns_the_stable_busy_problem()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        await using var blocker = await InsertUncommittedClaimAsync(harness, "idem-busy", "busy-key", screening, seats);
        var waiting = harness.ReserveAsync(screening, "idem-busy", "busy-key", seats);
        await WaitForIdempotencyLockWaitersAsync(harness, blocker.Connection.ProcessID, 1);
        using var response = await waiting;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("Booking.Idempotency.Busy", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        await blocker.RollbackAsync();
        Assert.Equal((0L, 0L), await harness.CountReservationsAsync(screening));
        Assert.Equal(0L, await CountIdempotencyRowsAsync(harness, "idem-busy", ReservationIdempotency.Operation, "busy-key"));
    }

    [Fact]
    public async Task C_successful_key_rejects_different_seats_and_screenings_without_mutating_inventory()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(2);
        var (otherScreening, otherSeats) = await harness.SeedSnapshotAsync(1, [seats[0]]);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        using (var initialized = await harness.InitializeAsync(otherScreening)) initialized.EnsureSuccessStatusCode();
        const string actor = "idem-mismatch";
        const string key = "mismatch-key";
        using (var first = await harness.ReserveAsync(screening, actor, key, [seats[0]])) Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        using (var differentSeat = await harness.ReserveAsync(screening, actor, key, [seats[1]]))
        {
            Assert.Equal(HttpStatusCode.Conflict, differentSeat.StatusCode);
            Assert.Contains("Booking.Idempotency.FingerprintMismatch", await differentSeat.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
        using (var differentScreening = await harness.ReserveAsync(otherScreening, actor, key, [seats[0]]))
        {
            Assert.Equal(HttpStatusCode.Conflict, differentScreening.StatusCode);
            Assert.Contains("Booking.Idempotency.FingerprintMismatch", await differentScreening.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
        Assert.Equal((0L, 0L), await harness.CountReservationsAsync(otherScreening));
        var inventory = await ReadInventoryAsync(harness, screening);
        Assert.Equal(1, inventory.Seats.Count(seat => seat.Availability == Booking.Domain.SeatAvailability.Available));
    }

    [Fact]
    public async Task D_seat_order_is_canonical_and_replay_returns_the_exact_original_payload()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(2);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        using var first = await harness.ReserveAsync(screening, "idem-canonical", "canonical-order", seats);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var original = await first.Content.ReadAsStringAsync();
        using var replay = await harness.ReserveAsync(screening, "idem-canonical", "canonical-order", seats.Reverse().ToArray());
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync());
        Assert.Equal(first.Headers.Location, replay.Headers.Location);
        Assert.Equal((1L, 2L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task E_actor_and_operation_are_part_of_the_durable_scope()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(2);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        const string key = "scope-key";
        using var first = await harness.ReserveAsync(screening, "scope-actor-a", key, [seats[0]]);
        using var otherActor = await harness.ReserveAsync(screening, "scope-actor-b", key, [seats[1]]);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherActor.StatusCode);

        await InsertCompletedOperationAsync(harness, "scope-actor-a", "Test.Operation", key,
            (await first.Content.ReadFromJsonAsync<Booking.Application.ReservationDto>())!);
        using var sameOperationReplay = await harness.ReserveAsync(screening, "scope-actor-a", key, [seats[0]]);
        Assert.Equal(HttpStatusCode.Created, sameOperationReplay.StatusCode);
        Assert.Equal(2L, await CountRowsByActorAndKeyAsync(harness, "scope-actor-a", key));
        Assert.Equal((2L, 2L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task F_failure_after_claim_before_reservation_insert_rolls_back_claim_and_allows_retry()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        await ExecuteSqlAsync(harness, "CREATE FUNCTION booking.qa_fail_reservation_insert() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.actor_id = 'idem-failure-f' THEN RAISE EXCEPTION 'injected before business completion'; END IF; RETURN NEW; END $$; CREATE TRIGGER qa_fail_reservation_insert BEFORE INSERT ON booking.reservations FOR EACH ROW EXECUTE FUNCTION booking.qa_fail_reservation_insert();");
        try
        {
            using (var failed = await harness.ReserveAsync(screening, "idem-failure-f", "retry-f", seats)) Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            Assert.Equal((0L, 0L), await harness.CountReservationsAsync(screening));
            Assert.Equal(0L, await CountIdempotencyRowsAsync(harness, "idem-failure-f", ReservationIdempotency.Operation, "retry-f"));
        }
        finally { await ExecuteSqlAsync(harness, "DROP TRIGGER qa_fail_reservation_insert ON booking.reservations; DROP FUNCTION booking.qa_fail_reservation_insert();"); }
        using var retry = await harness.ReserveAsync(screening, "idem-failure-f", "retry-f", seats);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task G_failure_after_inventory_mutation_rolls_back_business_and_idempotency_state()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        await ExecuteSqlAsync(harness, "CREATE FUNCTION booking.qa_fail_idempotency_completion() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.completed_at_utc IS NOT NULL THEN IF NOT EXISTS (SELECT 1 FROM booking.inventory_seats s JOIN booking.reservation_seats rs ON rs.screening_id = s.screening_id AND rs.seat_id = s.seat_id AND rs.reservation_id = NEW.reservation_id WHERE s.screening_id = NEW.screening_id AND s.seat_id = ANY(NEW.seat_ids) AND s.availability = 1 AND s.current_reservation_id = NEW.reservation_id) THEN RAISE EXCEPTION 'expected linked held seat before completion'; END IF; RAISE EXCEPTION 'injected after linked seat mutation before completion'; END IF; RETURN NEW; END $$; CREATE TRIGGER qa_fail_idempotency_completion BEFORE UPDATE ON booking.reservation_idempotency FOR EACH ROW EXECUTE FUNCTION booking.qa_fail_idempotency_completion();");
        try
        {
            using (var failed = await harness.ReserveAsync(screening, "idem-failure-g", "retry-g", seats)) Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            Assert.Equal((0L, 0L), await harness.CountReservationsAsync(screening));
            Assert.Equal(0L, await CountIdempotencyRowsAsync(harness, "idem-failure-g", ReservationIdempotency.Operation, "retry-g"));
            Assert.Equal(Booking.Domain.SeatAvailability.Available, Assert.Single((await ReadInventoryAsync(harness, screening)).Seats).Availability);
            Assert.Contains(harness.Logs.Entries, entry => entry.Exception is PostgresException exception &&
                exception.MessageText == "injected after linked seat mutation before completion");
        }
        finally { await ExecuteSqlAsync(harness, "DROP TRIGGER qa_fail_idempotency_completion ON booking.reservation_idempotency; DROP FUNCTION booking.qa_fail_idempotency_completion();"); }
        using var retry = await harness.ReserveAsync(screening, "idem-failure-g", "retry-g", seats);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task H_lost_response_can_be_recovered_in_a_fresh_request_scope()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        Guid reservationId;
        DateTimeOffset expiresAt;
        using (var lost = await harness.ReserveAsync(screening, "idem-lost", "lost-response", seats))
        {
            Assert.Equal(HttpStatusCode.Created, lost.StatusCode);
            var response = await lost.Content.ReadFromJsonAsync<Booking.Application.ReservationDto>();
            reservationId = response!.Id;
            expiresAt = response.ExpiresAtUtc;
            // Disposing this response models the client losing the committed response.
        }
        using var recovered = await harness.ReserveAsync(screening, "idem-lost", "lost-response", seats);
        var replay = await recovered.Content.ReadFromJsonAsync<Booking.Application.ReservationDto>();
        Assert.Equal(HttpStatusCode.Created, recovered.StatusCode);
        Assert.Equal(reservationId, replay!.Id);
        Assert.Equal(expiresAt, replay.ExpiresAtUtc);
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task I_post_commit_interceptor_failure_is_simulated_and_retry_resolves_committed_result()
    {
        var interceptor = new ThrowAfterFirstCommitInterceptor();
        Guid screeningId;
        Guid[] seatIds;
        await using (var harness = await CreateHarnessAsync(interceptor))
        {
            (screeningId, seatIds) = await harness.SeedSnapshotAsync(1);
            using (var initialized = await harness.InitializeAsync(screeningId)) initialized.EnsureSuccessStatusCode();
            interceptor.Arm();
            using var ambiguous = await harness.ReserveAsync(screeningId, "idem-ambiguous", "post-commit", seatIds);
            Assert.Equal(HttpStatusCode.InternalServerError, ambiguous.StatusCode);
            Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screeningId));
            var committed = await ReadCommittedResultAsync(harness, "idem-ambiguous", "post-commit");
            Assert.Equal(committed.ReservationId, committed.BusinessReservationId);
            Assert.Equal(committed.StoredCreatedAtUtc, committed.ReservationCreatedAtUtc);
            Assert.Equal(committed.StoredExpiresAtUtc, committed.ReservationExpiresAtUtc);
        }

        // This is a simulated exception after PostgreSQL confirmed COMMIT, not a network acknowledgement loss.
        await using var restarted = await CreateHarnessAsync();
        using var resolved = await restarted.ReserveAsync(screeningId, "idem-ambiguous", "post-commit", seatIds);
        var result = await resolved.Content.ReadFromJsonAsync<Booking.Application.ReservationDto>();
        Assert.Equal(HttpStatusCode.Created, resolved.StatusCode);
        Assert.Equal((await ReadCommittedResultAsync(restarted, "idem-ambiguous", "post-commit")).ReservationId, result!.Id);
        Assert.Equal((1L, 1L), await restarted.CountReservationsAsync(screeningId));
    }

    [Fact]
    public async Task J_failed_key_is_not_consumed_and_can_be_reused_after_the_seat_conflict()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(2);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        using (var winner = await harness.ReserveAsync(screening, "idem-seat-winner", "winner-key", [seats[0]]))
            Assert.Equal(HttpStatusCode.Created, winner.StatusCode);
        using (var rejected = await harness.ReserveAsync(screening, "idem-seat-loser", "loser-key", [seats[0]]))
            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Equal(0L, await CountIdempotencyRowsAsync(harness, "idem-seat-loser", ReservationIdempotency.Operation, "loser-key"));

        using var retry = await harness.ReserveAsync(screening, "idem-seat-loser", "loser-key", [seats[1]]);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal(1L, await CountIdempotencyRowsAsync(harness, "idem-seat-loser", ReservationIdempotency.Operation, "loser-key"));
        Assert.Equal((2L, 2L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task K_restart_durability_replays_from_a_new_host_and_dependency_scope()
    {
        var (screening, seats, reservationId, originalBody) = await CreateAndDisposeOriginalHostAsync();
        await using var restarted = await CreateHarnessAsync();
        using var replay = await restarted.ReserveAsync(screening, "idem-restart", "restart-key", seats);
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(originalBody, await replay.Content.ReadAsStringAsync());
        Assert.Equal(reservationId, (await replay.Content.ReadFromJsonAsync<Booking.Application.ReservationDto>())!.Id);
        Assert.Equal((1L, 1L), await restarted.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task L_replay_after_expiration_returns_original_creation_result_without_rebooking()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        using var first = await harness.ReserveAsync(screening, "idem-expired", "expired-key", seats);
        var originalBody = await first.Content.ReadAsStringAsync();
        var original = JsonSerializer.Deserialize<Booking.Application.ReservationDto>(originalBody, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        await harness.SetExpiredAsync(original.Id);
        await using (var scope = harness.Services.CreateAsyncScope())
            Assert.True(await scope.ServiceProvider.GetRequiredService<Booking.Application.IReservationExpiration>().ExpireNextAsync(default));
        using var replay = await harness.ReserveAsync(screening, "idem-expired", "expired-key", seats);
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(originalBody, await replay.Content.ReadAsStringAsync());
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
        Assert.Equal(Booking.Domain.SeatAvailability.Available, Assert.Single((await ReadInventoryAsync(harness, screening)).Seats).Availability);
    }

    [Fact]
    public async Task N_retention_deletes_only_completed_old_keys_in_bounded_batches()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(4);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        using (var old = await harness.ReserveAsync(screening, "idem-retention", "old-key", [seats[0]])) Assert.Equal(HttpStatusCode.Created, old.StatusCode);
        using (var secondOld = await harness.ReserveAsync(screening, "idem-retention", "old-key-two", [seats[1]])) Assert.Equal(HttpStatusCode.Created, secondOld.StatusCode);
        using (var recent = await harness.ReserveAsync(screening, "idem-retention", "recent-key", [seats[2]])) Assert.Equal(HttpStatusCode.Created, recent.StatusCode);
        await ExecuteSqlAsync(harness, "UPDATE booking.reservation_idempotency SET completed_at_utc = clock_timestamp() - interval '26 hours' WHERE actor_id = 'idem-retention' AND idempotency_key = 'old-key'");
        await ExecuteSqlAsync(harness, "UPDATE booking.reservation_idempotency SET completed_at_utc = clock_timestamp() - interval '25 hours' WHERE actor_id = 'idem-retention' AND idempotency_key = 'old-key-two'");
        await using (var scope = harness.Services.CreateAsyncScope())
        {
            var cleanup = scope.ServiceProvider.GetRequiredService<IReservationIdempotencyCleanup>();
            Assert.Equal(1, await cleanup.DeleteExpiredAsync(1, default));
            Assert.Equal(0L, await CountIdempotencyRowsAsync(harness, "idem-retention", ReservationIdempotency.Operation, "old-key"));
            Assert.Equal(1L, await CountIdempotencyRowsAsync(harness, "idem-retention", ReservationIdempotency.Operation, "old-key-two"));
            Assert.Equal((3L, 3L), await harness.CountReservationsAsync(screening));
            Assert.Equal(1, await cleanup.DeleteExpiredAsync(1, default));
            Assert.Equal(0, await cleanup.DeleteExpiredAsync(1, default));
        }
        Assert.Equal(0L, await CountIdempotencyRowsAsync(harness, "idem-retention", ReservationIdempotency.Operation, "old-key"));
        Assert.Equal(0L, await CountIdempotencyRowsAsync(harness, "idem-retention", ReservationIdempotency.Operation, "old-key-two"));
        Assert.Equal(1L, await CountIdempotencyRowsAsync(harness, "idem-retention", ReservationIdempotency.Operation, "recent-key"));
        Assert.Equal((3L, 3L), await harness.CountReservationsAsync(screening));
        using var reused = await harness.ReserveAsync(screening, "idem-retention", "old-key", [seats[3]]);
        Assert.Equal(HttpStatusCode.Created, reused.StatusCode);
        using var retainedMismatch = await harness.ReserveAsync(screening, "idem-retention", "recent-key", [seats[0]]);
        Assert.Equal(HttpStatusCode.Conflict, retainedMismatch.StatusCode);
        Assert.Equal(1L, await CountReservationByActorAsync(harness, screening, "idem-retention", seats[0]));
        Assert.Equal(Booking.Domain.SeatAvailability.Held, (await ReadInventoryAsync(harness, screening)).Seats.Single(seat => seat.SeatId == seats[0]).Availability);
        Assert.Equal((4L, 4L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task O_canceled_request_waiting_on_an_uncommitted_claim_leaves_no_durable_state()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        await using var seatBlocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await seatBlocker.OpenAsync();
        var seatBlockerPid = seatBlocker.ProcessID;
        await using var seatTransaction = await seatBlocker.BeginTransactionAsync();
        await using (var lockSeat = new NpgsqlCommand("SELECT seat_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat FOR NO KEY UPDATE", seatBlocker, seatTransaction))
        {
            lockSeat.Parameters.AddWithValue("screening", screening);
            lockSeat.Parameters.AddWithValue("seat", seats[0]);
            Assert.Equal(seats[0], (Guid)(await lockSeat.ExecuteScalarAsync())!);
        }

        var winner = harness.ReserveAsync(screening, "idem-cancel", "cancel-key", seats);
        var winnerPid = await WaitForBlockedBackendAsync(harness, seatBlockerPid, "FOR NO KEY UPDATE");
        using var cancellation = new CancellationTokenSource();
        var canceledFollower = harness.ReserveAsync(screening, "idem-cancel", "cancel-key", seats, cancellation.Token);
        await WaitForIdempotencyLockWaitersAsync(harness, winnerPid, 1);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceledFollower);
        await WaitForNoIdempotencyLockWaitersAsync(harness, winnerPid, TimeSpan.FromSeconds(2));
        Assert.Equal(winnerPid, await WaitForBlockedBackendAsync(harness, seatBlockerPid, "FOR NO KEY UPDATE", TimeSpan.FromSeconds(2)));
        await seatTransaction.CommitAsync();
        using var winningResponse = await winner;
        Assert.Equal(HttpStatusCode.Created, winningResponse.StatusCode);
        Assert.Equal(1L, await CountIdempotencyRowsAsync(harness, "idem-cancel", ReservationIdempotency.Operation, "cancel-key"));
        var winningBody = await winningResponse.Content.ReadAsStringAsync();
        using var replay = await harness.ReserveAsync(screening, "idem-cancel", "cancel-key", seats);
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(winningBody, await replay.Content.ReadAsStringAsync());
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
    }

    private async Task<(Guid Screening, Guid[] Seats, Guid Reservation, string Body)> CreateAndDisposeOriginalHostAsync()
    {
        await using var original = await CreateHarnessAsync();
        var (screening, seats) = await original.SeedSnapshotAsync(1);
        using (var initialized = await original.InitializeAsync(screening)) initialized.EnsureSuccessStatusCode();
        using var response = await original.ReserveAsync(screening, "idem-restart", "restart-key", seats);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<Booking.Application.ReservationDto>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        return (screening, seats, result.Id, body);
    }

    private static async Task<UncommittedClaim> InsertUncommittedClaimAsync(
        BookingPostgresTestHarness harness, string actor, string key, Guid screening, IReadOnlyList<Guid> seats)
    {
        var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        var transaction = await connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO booking.reservation_idempotency
                (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc)
            VALUES (@actor, @operation, @key, 1, @fingerprint, clock_timestamp())
            """, connection, transaction);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("operation", ReservationIdempotency.Operation);
        command.Parameters.AddWithValue("key", key);
        command.Parameters.AddWithValue("fingerprint", ReservationIdempotency.ComputeFingerprint(screening, seats));
        await command.ExecuteNonQueryAsync();
        return new UncommittedClaim(connection, transaction);
    }

    private static async Task WaitForIdempotencyLockWaitersAsync(BookingPostgresTestHarness harness, int blockerPid, int expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                SELECT count(*) FILTER (WHERE @blocker_pid = ANY(pg_blocking_pids(activity.pid)))
                FROM pg_stat_activity AS activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                  AND query ILIKE '%reservation_idempotency%'
                """, connection);
            command.Parameters.AddWithValue("blocker_pid", blockerPid);
            if (Convert.ToInt64(await command.ExecuteScalarAsync()) >= expected) return;
            await Task.Delay(20);
        }
        throw new TimeoutException($"Fewer than {expected} idempotency requests were observed blocked by PID {blockerPid}.");
    }

    private static async Task WaitForNoIdempotencyLockWaitersAsync(BookingPostgresTestHarness harness, int blockerPid, TimeSpan? observationLimit = null)
    {
        var deadline = DateTime.UtcNow + (observationLimit ?? TimeSpan.FromSeconds(10));
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                SELECT count(*) FILTER (WHERE @blocker_pid = ANY(pg_blocking_pids(activity.pid)))
                FROM pg_stat_activity AS activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                  AND query ILIKE '%reservation_idempotency%'
                """, connection);
            command.Parameters.AddWithValue("blocker_pid", blockerPid);
            if (Convert.ToInt64(await command.ExecuteScalarAsync()) == 0) return;
            await Task.Delay(20);
        }
        throw new TimeoutException($"The canceled request remained blocked by PID {blockerPid} in PostgreSQL.");
    }

    private static async Task<int> WaitForBlockedBackendAsync(BookingPostgresTestHarness harness, int blockerPid, string queryFragment, TimeSpan? observationLimit = null)
    {
        var deadline = DateTime.UtcNow + (observationLimit ?? TimeSpan.FromSeconds(10));
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                SELECT activity.pid
                FROM pg_stat_activity AS activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                  AND query ILIKE @query AND @blocker_pid = ANY(pg_blocking_pids(activity.pid))
                LIMIT 1
                """, connection);
            command.Parameters.AddWithValue("query", $"%{queryFragment}%");
            command.Parameters.AddWithValue("blocker_pid", blockerPid);
            var value = await command.ExecuteScalarAsync();
            if (value is int pid) return pid;
            await Task.Delay(20);
        }
        throw new TimeoutException($"No PostgreSQL backend was observed blocked by PID {blockerPid} for '{queryFragment}'.");
    }

    private static async Task<long> CountReservationByActorAsync(BookingPostgresTestHarness harness, Guid screening, string actor, Guid seat)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM booking.reservations r JOIN booking.reservation_seats rs ON rs.reservation_id = r.id WHERE r.screening_id = @screening AND r.actor_id = @actor AND rs.seat_id = @seat", connection);
        command.Parameters.AddWithValue("screening", screening);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("seat", seat);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task<PersistedCommit> ReadCommittedResultAsync(BookingPostgresTestHarness harness, string actor, string key)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT idem.reservation_id, reservation.id,
                   idem.original_created_at_utc, reservation.created_at_utc,
                   idem.original_expires_at_utc, reservation.expires_at_utc
            FROM booking.reservation_idempotency AS idem
            JOIN booking.reservations AS reservation
              ON reservation.screening_id = idem.screening_id AND reservation.id = idem.reservation_id
            WHERE idem.actor_id = @actor AND idem.operation = @operation AND idem.idempotency_key = @key
            """, connection);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("operation", ReservationIdempotency.Operation);
        command.Parameters.AddWithValue("key", key);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return new PersistedCommit(
            reader.GetGuid(0), reader.GetGuid(1),
            reader.GetFieldValue<DateTimeOffset>(2), reader.GetFieldValue<DateTimeOffset>(3),
            reader.GetFieldValue<DateTimeOffset>(4), reader.GetFieldValue<DateTimeOffset>(5));
    }

    private static async Task InsertCompletedOperationAsync(BookingPostgresTestHarness harness, string actor, string operation, string key,
        Booking.Application.ReservationDto result)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO booking.reservation_idempotency
                (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc,
                 completed_at_utc, reservation_id, screening_id, seat_ids, original_created_at_utc, original_expires_at_utc)
            VALUES (@actor, @operation, @key, 1, @fingerprint, clock_timestamp(), clock_timestamp(),
                    @reservation, @screening, @seats, @created, @expires)
            """, connection);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("operation", operation);
        command.Parameters.AddWithValue("key", key);
        command.Parameters.AddWithValue("fingerprint", new byte[32]);
        command.Parameters.AddWithValue("reservation", result.Id);
        command.Parameters.AddWithValue("screening", result.ScreeningId);
        command.Parameters.AddWithValue("seats", result.SeatIds.ToArray());
        command.Parameters.AddWithValue("created", result.CreatedAtUtc);
        command.Parameters.AddWithValue("expires", result.ExpiresAtUtc);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<long> CountIdempotencyRowsAsync(BookingPostgresTestHarness harness, string actor, string operation, string key)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM booking.reservation_idempotency WHERE actor_id = @actor AND operation = @operation AND idempotency_key = @key", connection);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("operation", operation);
        command.Parameters.AddWithValue("key", key);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task<long> CountRowsByActorAndKeyAsync(BookingPostgresTestHarness harness, string actor, string key)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM booking.reservation_idempotency WHERE actor_id = @actor AND idempotency_key = @key", connection);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("key", key);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task<Guid> FindScreeningByActorAsync(CatalogPostgresFixture fixture, string actor)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT screening_id FROM booking.reservations WHERE actor_id = @actor", connection);
        command.Parameters.AddWithValue("actor", actor);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<Guid[]> ReadSeatIdsAsync(CatalogPostgresFixture fixture, Guid screening)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT seat_id FROM booking.reservation_seats WHERE screening_id = @screening ORDER BY seat_id", connection);
        command.Parameters.AddWithValue("screening", screening);
        var seats = new List<Guid>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) seats.Add(reader.GetGuid(0));
        return seats.ToArray();
    }

    private static async Task<Booking.Application.InventoryDto> ReadInventoryAsync(BookingPostgresTestHarness harness, Guid screening) =>
        (await (await harness.Client.GetAsync($"/api/v1/booking/screenings/{screening}/availability")).Content.ReadFromJsonAsync<Booking.Application.InventoryDto>())!;

    private static async Task ExecuteSqlAsync(BookingPostgresTestHarness harness, string sql)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private sealed class ThrowAfterFirstCommitInterceptor : DbTransactionInterceptor
    {
        private int _thrown;
        private int _armed;

        public void Arm() => Volatile.Write(ref _armed, 1);

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (Volatile.Read(ref _armed) == 1 && Interlocked.Exchange(ref _thrown, 1) == 0)
                throw new InvalidOperationException("Injected exception after PostgreSQL acknowledged COMMIT.");
            return Task.CompletedTask;
        }
    }

    private sealed record PersistedCommit(Guid ReservationId, Guid BusinessReservationId,
        DateTimeOffset StoredCreatedAtUtc, DateTimeOffset ReservationCreatedAtUtc,
        DateTimeOffset StoredExpiresAtUtc, DateTimeOffset ReservationExpiresAtUtc);

    private sealed class UncommittedClaim(NpgsqlConnection connection, NpgsqlTransaction transaction) : IAsyncDisposable
    {
        public NpgsqlConnection Connection { get; } = connection;
        public NpgsqlTransaction Transaction { get; } = transaction;

        public Task RollbackAsync() => Transaction.RollbackAsync();

        public async ValueTask DisposeAsync()
        {
            await Transaction.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }
}
