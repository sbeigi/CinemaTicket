using System.Net;
using System.Net.Http.Json;
using Booking.Application;
using Booking.Contracts;
using Booking.Domain;
using CinemaTicket.Application.Results;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class BookingPostgresConcurrencyTests(CatalogPostgresFixture database)
{
    private async Task<BookingPostgresTestHarness> CreateHarnessAsync()
    {
        var harness = new BookingPostgresTestHarness(database);
        await harness.MigrateAsync();
        return harness;
    }

    [Fact]
    public async Task A_single_seat_contention_creates_exactly_one_hold()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);

        await using var blocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await blocker.OpenAsync();
        var blockerPid = blocker.ProcessID;
        await using var tx = await blocker.BeginTransactionAsync();
        await using (var lockSeat = new NpgsqlCommand("SELECT seat_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat FOR NO KEY UPDATE", blocker, tx))
        {
            lockSeat.Parameters.AddWithValue("screening", screening);
            lockSeat.Parameters.AddWithValue("seat", seats[0]);
            Assert.Equal(seats[0], (Guid)(await lockSeat.ExecuteScalarAsync())!);
        }

        var pendingResponses = Enumerable.Range(0, 24)
            .Select(index => harness.ReserveAsync(screening, $"contender-{index}", [seats[0]])).ToArray();
        var lockReleased = false;
        try
        {
            await WaitForSeatLockWaiterCountAsync(harness, 20, blockerPid);
            await tx.CommitAsync();
            lockReleased = true;
            var responses = await Task.WhenAll(pendingResponses);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            Assert.Equal(23, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
            Assert.All(responses, response => Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict));
            var winnerIndex = Array.FindIndex(responses, response => response.StatusCode == HttpStatusCode.Created);
            using (var ownRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/booking/reservations/{(await responses[winnerIndex].Content.ReadFromJsonAsync<ReservationDto>())!.Id}"))
            {
                ownRequest.Headers.Add("X-Actor-Id", $"contender-{winnerIndex}");
                using var ownResponse = await harness.Client.SendAsync(ownRequest);
                Assert.Equal(HttpStatusCode.OK, ownResponse.StatusCode);
                using var otherRequest = new HttpRequestMessage(HttpMethod.Get, ownRequest.RequestUri);
                otherRequest.Headers.Add("X-Actor-Id", "different-actor");
                using var otherResponse = await harness.Client.SendAsync(otherRequest);
                Assert.Equal(HttpStatusCode.NotFound, otherResponse.StatusCode);
            }
            using var availability = await harness.Client.GetAsync($"/api/v1/booking/screenings/{screening}/availability");
            var inventory = await availability.Content.ReadFromJsonAsync<InventoryDto>();
            Assert.Equal(SeatAvailability.Held, Assert.Single(inventory!.Seats).Availability);
            Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
        }
        finally
        {
            if (!lockReleased) await tx.RollbackAsync();
            try { foreach (var response in await Task.WhenAll(pendingResponses)) response.Dispose(); }
            catch { }
        }
    }

    [Fact]
    public async Task Existing_exact_replay_does_not_attempt_a_second_idempotency_insert()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);

        const string actor = "replay-insert-guard";
        const string key = "replay-insert-guard-key";
        using (var first = await harness.ReserveAsync(screening, actor, key, seats))
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        await ExecuteSqlAsync(harness, """
            CREATE OR REPLACE FUNCTION booking.qa_reject_existing_idempotency_insert() RETURNS trigger
            LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.actor_id = 'replay-insert-guard' AND NEW.idempotency_key = 'replay-insert-guard-key' THEN
                    RAISE EXCEPTION 'replay attempted a redundant idempotency insert';
                END IF;
                RETURN NEW;
            END;
            $$;
            CREATE TRIGGER qa_reject_existing_idempotency_insert
            BEFORE INSERT ON booking.reservation_idempotency
            FOR EACH ROW EXECUTE FUNCTION booking.qa_reject_existing_idempotency_insert();
            """);
        try
        {
            using var replay = await harness.ReserveAsync(screening, actor, key, seats);
            Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
            Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
        }
        finally
        {
            await ExecuteSqlAsync(harness, "DROP TRIGGER IF EXISTS qa_reject_existing_idempotency_insert ON booking.reservation_idempotency; DROP FUNCTION IF EXISTS booking.qa_reject_existing_idempotency_insert();");
        }
    }

    [Fact]
    public async Task B_unavailable_member_rolls_back_the_entire_multi_seat_request()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(2);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        using (var first = await harness.ReserveAsync(screening, "owner-a", [seats[0]])) Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        using (var conflict = await harness.ReserveAsync(screening, "owner-b", [seats[0], seats[1]])) Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using (var missing = await harness.ReserveAsync(screening, "owner-c", [seats[1], Guid.NewGuid()])) Assert.Equal(HttpStatusCode.Conflict, missing.StatusCode);
        using (var wrongScreening = await harness.ReserveAsync(Guid.NewGuid(), "owner-d", [seats[1]])) Assert.Equal(HttpStatusCode.Conflict, wrongScreening.StatusCode);
        using var availability = await harness.Client.GetAsync($"/api/v1/booking/screenings/{screening}/availability");
        var inventory = await availability.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.Equal(SeatAvailability.Held, inventory!.Seats.Single(x => x.SeatId == seats[0]).Availability);
        Assert.Equal(SeatAvailability.Available, inventory.Seats.Single(x => x.SeatId == seats[1]).Availability);
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task C_overlapping_sets_never_hold_the_shared_seat_twice_or_leave_a_partial_hold()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(3);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        await using var blocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await blocker.OpenAsync();
        var blockerPid = blocker.ProcessID;
        await using var tx = await blocker.BeginTransactionAsync();
        await using (var lockSeat = new NpgsqlCommand("SELECT seat_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat FOR NO KEY UPDATE", blocker, tx))
        {
            lockSeat.Parameters.AddWithValue("screening", screening);
            lockSeat.Parameters.AddWithValue("seat", seats[1]);
            Assert.Equal(seats[1], (Guid)(await lockSeat.ExecuteScalarAsync())!);
        }
        var pendingResponses = new[] {
            harness.ReserveAsync(screening, "overlap-left", [seats[0], seats[1]]),
            harness.ReserveAsync(screening, "overlap-right", [seats[1], seats[2]])
        };
        var lockReleased = false;
        try
        {
            await WaitForSeatLockWaiterCountAsync(harness, 2, blockerPid);
            await tx.CommitAsync();
            lockReleased = true;
            var responses = await Task.WhenAll(pendingResponses);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            using var availability = await harness.Client.GetAsync($"/api/v1/booking/screenings/{screening}/availability");
            var inventory = await availability.Content.ReadFromJsonAsync<InventoryDto>();
            Assert.Equal(SeatAvailability.Held, inventory!.Seats.Single(x => x.SeatId == seats[1]).Availability);
            var held = inventory.Seats.Where(x => x.Availability == SeatAvailability.Held).Select(x => x.SeatId).ToHashSet();
            Assert.Equal(2, held.Count);
            var winner = await Task.WhenAll(responses.Where(x => x.StatusCode == HttpStatusCode.Created).Select(async x => (await x.Content.ReadFromJsonAsync<ReservationDto>())!));
            Assert.Equal(winner.Single().SeatIds.Order(), held.Order());
            Assert.Equal((1L, 2L), await harness.CountReservationsAsync(screening));
        }
        finally
        {
            if (!lockReleased) await tx.RollbackAsync();
            try { foreach (var response in await Task.WhenAll(pendingResponses)) response.Dispose(); }
            catch { }
        }
    }

    [Fact]
    public async Task D_disjoint_seat_sets_can_be_reserved_concurrently()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(2);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        await using var blocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await blocker.OpenAsync();
        var blockerPid = blocker.ProcessID;
        await using var tx = await blocker.BeginTransactionAsync();
        await using (var lockSeat = new NpgsqlCommand("SELECT seat_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat FOR NO KEY UPDATE", blocker, tx))
        {
            lockSeat.Parameters.AddWithValue("screening", screening);
            lockSeat.Parameters.AddWithValue("seat", seats[0]);
            Assert.Equal(seats[0], (Guid)(await lockSeat.ExecuteScalarAsync())!);
        }
        var overlapping = harness.ReserveAsync(screening, "independent-left", [seats[0]]);
        await WaitForSeatLockBlockAsync(harness, blockerPid);
        using var independent = await harness.ReserveAsync(screening, "independent-right", [seats[1]]);
        Assert.Equal(HttpStatusCode.Created, independent.StatusCode); // Completes while the other seat's row lock is still held.
        await tx.CommitAsync();
        using var contested = await overlapping;
        try
        {
            Assert.Equal(HttpStatusCode.Created, contested.StatusCode);
            Assert.Equal((2L, 2L), await harness.CountReservationsAsync(screening));
        }
        finally { contested.Dispose(); }
    }

    [Fact]
    public async Task E_concurrent_inventory_initialization_is_idempotent_and_preserves_a_hold()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(2);
        await using var blocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await blocker.OpenAsync();
        var blockerPid = blocker.ProcessID;
        await using var tx = await blocker.BeginTransactionAsync();
        await using (var lockTable = new NpgsqlCommand("LOCK TABLE booking.screening_inventories IN SHARE MODE", blocker, tx))
            await lockTable.ExecuteNonQueryAsync();

        var pendingInitializations = Enumerable.Range(0, 12).Select(_ => harness.InitializeAsync(screening)).ToArray();
        var lockReleased = false;
        try
        {
            await WaitForActivityLockWaiterCountAsync(harness, "INSERT INTO booking.screening_inventories", 10, blockerPid);
            await tx.CommitAsync();
            lockReleased = true;
            var initializations = await Task.WhenAll(pendingInitializations);
            Assert.All(initializations, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
            foreach (var response in initializations) response.Dispose();
        }
        finally
        {
            if (!lockReleased) await tx.RollbackAsync();
            try { foreach (var response in await Task.WhenAll(pendingInitializations)) response.Dispose(); }
            catch { }
        }

        using (var hold = await harness.ReserveAsync(screening, "initializer-hold", [seats[0]])) Assert.Equal(HttpStatusCode.Created, hold.StatusCode);
        var repeated = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => harness.InitializeAsync(screening)));
        try { Assert.All(repeated, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode)); }
        finally { foreach (var response in repeated) response.Dispose(); }
        using var availability = await harness.Client.GetAsync($"/api/v1/booking/screenings/{screening}/availability");
        var inventory = await availability.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.Equal(2, inventory!.Seats.Count);
        Assert.Equal(SeatAvailability.Held, inventory.Seats.Single(x => x.SeatId == seats[0]).Availability);
        Assert.Equal(SeatAvailability.Available, inventory.Seats.Single(x => x.SeatId == seats[1]).Availability);
        Assert.Equal((1L, 1L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task E2_conflicting_snapshot_is_rejected_without_overwriting_existing_inventory()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        using (var hold = await harness.ReserveAsync(screening, "snapshot-conflict", [seats[0]])) Assert.Equal(HttpStatusCode.Created, hold.StatusCode);
        await harness.ChangeSnapshotAsync(screening, seats[0]);

        using var conflicting = await harness.InitializeAsync(screening);
        Assert.Equal(HttpStatusCode.Conflict, conflicting.StatusCode);
        Assert.Contains("Booking.Snapshot.Conflict", await conflicting.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var availability = await harness.Client.GetAsync($"/api/v1/booking/screenings/{screening}/availability");
        var inventory = await availability.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.Equal(1, inventory!.LayoutVersion);
        Assert.Equal("Standard", Assert.Single(inventory.Seats).Category);
        Assert.Equal(SeatAvailability.Held, inventory.Seats[0].Availability);
    }

    [Fact]
    public async Task F_expiration_releases_only_expired_holds_and_keeps_confirmed_reservations()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(3);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        var expiredId = await ReserveIdAsync(harness, screening, "expired", seats[0]);
        var unexpiredId = await ReserveIdAsync(harness, screening, "unexpired", seats[1]);
        var confirmedId = await ReserveIdAsync(harness, screening, "confirmed", seats[2]);
        await harness.SetExpiredAsync(expiredId);
        await ConfirmAsync(harness, confirmedId);
        await harness.SetExpiredAtUtcAsync(confirmedId, DateTimeOffset.UtcNow.AddMinutes(-1));
        Assert.True(await ExpireOneAsync(harness));

        var statuses = await ReadStatesAsync(harness, screening);
        Assert.Equal((2, 0), statuses[expiredId]);
        Assert.Equal((0, 1), statuses[unexpiredId]);
        Assert.Equal((1, 2), statuses[confirmedId]);
    }

    [Fact]
    public async Task F2_one_scoped_store_can_hold_multiple_independent_seats_without_stale_tracking()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(2);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        await using var scope = harness.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IBookingStore>();
        var first = await store.ReserveAsync(screening, "same-scope", "same-seat-request", [seats[0]], CancellationToken.None);
        var repeat = await store.ReserveAsync(screening, "same-scope", "same-seat-request", [seats[0]], CancellationToken.None);
        var second = await store.ReserveAsync(screening, "same-scope", "different-seat-request", [seats[1]], CancellationToken.None);
        Assert.True(first.IsSuccess, first.Error?.Code);
        Assert.True(repeat.IsSuccess, repeat.Error?.Code);
        Assert.Equal(first.Value.Id, repeat.Value.Id);
        Assert.True(second.IsSuccess, second.Error?.Code);
        Assert.Equal((2L, 2L), await harness.CountReservationsAsync(screening));
    }

    [Fact]
    public async Task F3_expiry_rechecks_database_time_after_waiting_for_a_seat_lock()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        var reservationId = await ReserveIdAsync(harness, screening, "after-lock-clock", seats[0]);
        var expiry = await harness.SetExpiryAfterDatabaseDelayAsync(reservationId, TimeSpan.FromSeconds(3));

        await using var blocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await blocker.OpenAsync();
        var blockerPid = blocker.ProcessID;
        await using var tx = await blocker.BeginTransactionAsync();
        await using (var lockSeat = new NpgsqlCommand("SELECT seat_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat FOR NO KEY UPDATE", blocker, tx))
        {
            lockSeat.Parameters.AddWithValue("screening", screening);
            lockSeat.Parameters.AddWithValue("seat", seats[0]);
            Assert.Equal(seats[0], (Guid)(await lockSeat.ExecuteScalarAsync())!);
        }

        var confirmation = ConfirmOutcomeAsync(harness, reservationId);
        await WaitForSeatLockBlockAsync(harness, blockerPid);
        await WaitForDatabaseTimeAsync(harness, expiry);
        Assert.False(await ExpireOneAsync(harness)); // SKIP LOCKED cannot finalize while confirmation owns the reservation row.
        await tx.CommitAsync();
        Assert.Equal(ReservationConfirmationOutcome.Expired, (await confirmation).Outcome);
        Assert.True(await ExpireOneAsync(harness));
        Assert.Equal((2, 0), (await ReadStatesAsync(harness, screening))[reservationId]);
    }

    [Fact]
    public async Task G_multiple_scoped_expiration_processors_cooperate_without_double_finalizing()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(8);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        var ids = new Guid[seats.Length];
        for (var index = 0; index < seats.Length; index++) ids[index] = await ReserveIdAsync(harness, screening, $"worker-{index}", seats[index]);
        var firstExpiredAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        await harness.SetExpiredAtUtcAsync(ids[0], firstExpiredAt);
        await using var blocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await blocker.OpenAsync();
        var blockerPid = blocker.ProcessID;
        await using var tx = await blocker.BeginTransactionAsync();
        await using (var lockSeat = new NpgsqlCommand("SELECT seat_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat FOR NO KEY UPDATE", blocker, tx))
        {
            lockSeat.Parameters.AddWithValue("screening", screening);
            lockSeat.Parameters.AddWithValue("seat", seats[0]);
            Assert.Equal(seats[0], (Guid)(await lockSeat.ExecuteScalarAsync())!);
        }
        var blockedFirstWorker = ExpireOneAsync(harness);
        await WaitForSeatLockBlockAsync(harness, blockerPid);
        foreach (var id in ids.Skip(1)) await harness.SetExpiredAtUtcAsync(id, firstExpiredAt);
        var otherWorkers = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            var count = 0;
            for (var attempt = 0; attempt <= ids.Length; attempt++)
            {
                if (!await ExpireOneAsync(harness)) return count;
                count++;
            }
            throw new InvalidOperationException("Concurrent expiration returned more successful reservations than the bounded fixture contains.");
        }));
        await tx.CommitAsync();
        Assert.True(await blockedFirstWorker);
        Assert.Equal(ids.Length, otherWorkers.Sum() + 1);
        var states = await ReadStatesAsync(harness, screening);
        Assert.All(ids, id => Assert.Equal((2, 0), states[id]));
        using var availability = await harness.Client.GetAsync($"/api/v1/booking/screenings/{screening}/availability");
        var inventory = await availability.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.All(inventory!.Seats, seat => Assert.Equal(SeatAvailability.Available, seat.Availability));
    }

    [Fact]
    public async Task I_stale_expiration_cannot_release_a_seat_reassigned_to_a_newer_reservation()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        var staleReservationId = await ReserveIdAsync(harness, screening, "stale-owner", seats[0]);
        await harness.SetExpiredAsync(staleReservationId);

        await using var blocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await blocker.OpenAsync();
        var blockerPid = blocker.ProcessID;
        await using var tx = await blocker.BeginTransactionAsync();
        await using (var lockSeat = new NpgsqlCommand("SELECT seat_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat FOR NO KEY UPDATE", blocker, tx))
        {
            lockSeat.Parameters.AddWithValue("screening", screening);
            lockSeat.Parameters.AddWithValue("seat", seats[0]);
            Assert.Equal(seats[0], (Guid)(await lockSeat.ExecuteScalarAsync())!);
        }
        var staleExpiration = ExpireOneAsync(harness);
        await WaitForSeatLockBlockAsync(harness, blockerPid);
        var newReservationId = Guid.NewGuid();
        await using (var addNewOwner = new NpgsqlCommand("INSERT INTO booking.reservations (id, screening_id, actor_id, created_at_utc, expires_at_utc, status) VALUES (@id, @screening, 'new-owner', clock_timestamp(), clock_timestamp() + interval '5 minutes', 0)", blocker, tx))
        {
            addNewOwner.Parameters.AddWithValue("id", newReservationId);
            addNewOwner.Parameters.AddWithValue("screening", screening);
            await addNewOwner.ExecuteNonQueryAsync();
        }
        await using (var addLink = new NpgsqlCommand("INSERT INTO booking.reservation_seats (screening_id, reservation_id, seat_id) VALUES (@screening, @id, @seat)", blocker, tx))
        {
            addLink.Parameters.AddWithValue("id", newReservationId);
            addLink.Parameters.AddWithValue("screening", screening);
            addLink.Parameters.AddWithValue("seat", seats[0]);
            await addLink.ExecuteNonQueryAsync();
        }
        await using (var reassignSeat = new NpgsqlCommand("UPDATE booking.inventory_seats SET availability = 1, current_reservation_id = @id WHERE screening_id = @screening AND seat_id = @seat", blocker, tx))
        {
            reassignSeat.Parameters.AddWithValue("id", newReservationId);
            reassignSeat.Parameters.AddWithValue("screening", screening);
            reassignSeat.Parameters.AddWithValue("seat", seats[0]);
            Assert.Equal(1, await reassignSeat.ExecuteNonQueryAsync());
        }
        await tx.CommitAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => staleExpiration);
        await ExecuteReservationCleanupAsync(harness, staleReservationId);
        var currentOwner = await ReadSeatOwnerAsync(harness, screening, seats[0]);
        Assert.Equal((1, (Guid?)newReservationId), currentOwner);
    }

    [Fact]
    public async Task H_expired_reservation_locked_by_worker_wins_against_waiting_confirmation()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        var reservationId = await ReserveIdAsync(harness, screening, "expiry-wins", seats[0]);
        await harness.SetExpiredAsync(reservationId);

        await using var blocker = new NpgsqlConnection(harness.Database.ConnectionString);
        await blocker.OpenAsync();
        var blockerPid = blocker.ProcessID;
        await using var tx = await blocker.BeginTransactionAsync();
        await using (var lockSeat = new NpgsqlCommand("SELECT seat_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat FOR NO KEY UPDATE", blocker, tx))
        {
            lockSeat.Parameters.AddWithValue("screening", screening);
            lockSeat.Parameters.AddWithValue("seat", seats[0]);
            Assert.Equal(seats[0], (Guid)(await lockSeat.ExecuteScalarAsync())!);
        }

        var expiration = ExpireOneAsync(harness);
        var expirationWorkerPid = await WaitForBlockedBackendAsync(harness, blockerPid, "FOR NO KEY UPDATE OF seat");
        var confirmation = ConfirmOutcomeAsync(harness, reservationId);
        await WaitForBackendBlockedByAsync(harness, expirationWorkerPid, "FOR UPDATE");
        await tx.CommitAsync();

        Assert.True(await expiration);
        Assert.Equal(ReservationConfirmationOutcome.Expired, (await confirmation).Outcome);
        Assert.Equal((2, 0), (await ReadStatesAsync(harness, screening))[reservationId]);
    }

    [Fact]
    public async Task J_failure_after_reservation_insert_rolls_back_reservation_and_seat_changes()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        await ExecuteSqlAsync(harness, "CREATE OR REPLACE FUNCTION booking.qa_fail_reservation_link() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'injected test failure'; END; $$; CREATE TRIGGER qa_fail_reservation_link BEFORE INSERT ON booking.reservation_seats FOR EACH ROW EXECUTE FUNCTION booking.qa_fail_reservation_link();");
        try
        {
            var logStart = harness.Logs.Entries.Length;
            using var response = await harness.ReserveAsync(screening, "transaction-failure", [seats[0]]);
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("injected test failure", body, StringComparison.Ordinal);
            Assert.DoesNotContain("P0001", body, StringComparison.Ordinal);
            Assert.Single(harness.Logs.Entries.Skip(logStart), entry => entry.Level >= Microsoft.Extensions.Logging.LogLevel.Error && entry.Exception is not null);
            Assert.Equal((0L, 0L), await harness.CountReservationsAsync(screening));
            using var availability = await harness.Client.GetAsync($"/api/v1/booking/screenings/{screening}/availability");
            var inventory = await availability.Content.ReadFromJsonAsync<InventoryDto>();
            Assert.Equal(SeatAvailability.Available, Assert.Single(inventory!.Seats).Availability);
        }
        finally
        {
            await ExecuteSqlAsync(harness, "DROP TRIGGER IF EXISTS qa_fail_reservation_link ON booking.reservation_seats; DROP FUNCTION IF EXISTS booking.qa_fail_reservation_link();");
        }
    }

    [Fact]
    public async Task K_expiration_resumes_from_durable_state_in_a_fresh_processing_scope()
    {
        await using var harness = await CreateHarnessAsync();
        var (screening, seats) = await harness.SeedSnapshotAsync(1);
        using (var initialized = await harness.InitializeAsync(screening)) Assert.Equal(HttpStatusCode.OK, initialized.StatusCode);
        var reservationId = await ReserveIdAsync(harness, screening, "restart", seats[0]);
        await harness.SetExpiredAsync(reservationId);
        Assert.True(await ExpireOneAsync(harness)); // Resolves IReservationExpiration in a new async DI scope per invocation.
        Assert.False(await ExpireOneAsync(harness));
        Assert.Equal((2, 0), (await ReadStatesAsync(harness, screening))[reservationId]);
    }

    private static async Task<Guid> ReserveIdAsync(BookingPostgresTestHarness harness, Guid screeningId, string actor, Guid seatId)
    {
        using var response = await harness.ReserveAsync(screeningId, actor, [seatId]);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReservationDto>())!.Id;
    }

    private static async Task ConfirmAsync(BookingPostgresTestHarness harness, Guid reservationId)
    {
        Assert.Equal(ReservationConfirmationOutcome.Confirmed, (await ConfirmOutcomeAsync(harness, reservationId)).Outcome);
    }

    private static async Task<ReservationConfirmationResult> ConfirmOutcomeAsync(BookingPostgresTestHarness harness, Guid reservationId)
    {
        await using var scope = harness.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IReservationConfirmation>().ConfirmAsync(reservationId, CancellationToken.None);
    }

    private static async Task<bool> ExpireOneAsync(BookingPostgresTestHarness harness)
    {
        await using var scope = harness.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IReservationExpiration>().ExpireNextAsync(CancellationToken.None);
    }

    private static async Task<Dictionary<Guid, (int Status, int Availability)>> ReadStatesAsync(BookingPostgresTestHarness harness, Guid screeningId)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT r.id, r.status, s.availability FROM booking.reservations r JOIN booking.inventory_seats s ON s.screening_id = r.screening_id AND s.current_reservation_id = r.id WHERE r.screening_id = @screening UNION ALL SELECT r.id, r.status, s.availability FROM booking.reservations r JOIN booking.reservation_seats rs ON rs.reservation_id = r.id JOIN booking.inventory_seats s ON s.screening_id = rs.screening_id AND s.seat_id = rs.seat_id WHERE r.screening_id = @screening AND r.status = 2", connection);
        command.Parameters.AddWithValue("screening", screeningId);
        await using var reader = await command.ExecuteReaderAsync();
        var states = new Dictionary<Guid, (int, int)>();
        while (await reader.ReadAsync()) states[reader.GetGuid(0)] = (reader.GetInt16(1), reader.GetInt16(2));
        return states;
    }

    private static async Task<(int Availability, Guid? ReservationId)> ReadSeatOwnerAsync(BookingPostgresTestHarness harness, Guid screeningId, Guid seatId)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT availability, current_reservation_id FROM booking.inventory_seats WHERE screening_id = @screening AND seat_id = @seat", connection);
        command.Parameters.AddWithValue("screening", screeningId);
        command.Parameters.AddWithValue("seat", seatId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetInt16(0), reader.IsDBNull(1) ? null : reader.GetGuid(1));
    }

    private static async Task ExecuteSqlAsync(BookingPostgresTestHarness harness, string sql)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task WaitForSeatLockBlockAsync(BookingPostgresTestHarness harness, int blockerPid)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_stat_activity AS activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query ILIKE '%FOR NO KEY UPDATE%' AND @blocker_pid = ANY (pg_blocking_pids(activity.pid)))", connection);
            command.Parameters.AddWithValue("blocker_pid", blockerPid);
            if ((bool)(await command.ExecuteScalarAsync())!) return;
            await Task.Delay(10);
        }
        throw new TimeoutException("Expiration operation did not block on the held seat row lock.");
    }

    private static async Task WaitForSeatLockWaiterCountAsync(BookingPostgresTestHarness harness, int expected, int blockerPid)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT count(*), count(*) FILTER (WHERE @blocker_pid = ANY (pg_blocking_pids(activity.pid))) FROM pg_stat_activity AS activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query ILIKE '%FOR NO KEY UPDATE%'", connection);
            command.Parameters.AddWithValue("blocker_pid", blockerPid);
            await using var reader = await command.ExecuteReaderAsync();
            await reader.ReadAsync();
            if (reader.GetInt64(0) >= expected && reader.GetInt64(1) >= 1) return;
            await Task.Delay(10);
        }
        throw new TimeoutException($"Only fewer than {expected} reservation requests reached the held seat row lock.");
    }

    private static async Task WaitForActivityLockWaiterCountAsync(BookingPostgresTestHarness harness, string queryFragment, int expected, int blockerPid)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT count(*), count(*) FILTER (WHERE @blocker_pid = ANY (pg_blocking_pids(activity.pid))) FROM pg_stat_activity AS activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query ILIKE @query", connection);
            command.Parameters.AddWithValue("query", $"%{queryFragment}%");
            command.Parameters.AddWithValue("blocker_pid", blockerPid);
            await using var reader = await command.ExecuteReaderAsync();
            await reader.ReadAsync();
            if (reader.GetInt64(0) >= expected && reader.GetInt64(1) >= 1) return;
            await Task.Delay(10);
        }
        throw new TimeoutException($"Fewer than {expected} database operations reached the held row lock for query fragment '{queryFragment}'.");
    }

    private static async Task<int> WaitForBlockedBackendAsync(BookingPostgresTestHarness harness, int blockerPid, string queryFragment)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT activity.pid FROM pg_stat_activity AS activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query ILIKE @query AND @blocker_pid = ANY (pg_blocking_pids(activity.pid)) LIMIT 1", connection);
            command.Parameters.AddWithValue("query", $"%{queryFragment}%");
            command.Parameters.AddWithValue("blocker_pid", blockerPid);
            var value = await command.ExecuteScalarAsync();
            if (value is int pid) return pid;
            await Task.Delay(10);
        }
        throw new TimeoutException($"No backend was observed blocked by PID {blockerPid} for '{queryFragment}'.");
    }

    private static async Task WaitForBackendBlockedByAsync(BookingPostgresTestHarness harness, int blockerPid, string queryFragment)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_stat_activity AS activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query ILIKE @query AND @blocker_pid = ANY (pg_blocking_pids(activity.pid)))", connection);
            command.Parameters.AddWithValue("query", $"%{queryFragment}%");
            command.Parameters.AddWithValue("blocker_pid", blockerPid);
            if ((bool)(await command.ExecuteScalarAsync())!) return;
            await Task.Delay(10);
        }
        throw new TimeoutException($"No backend was observed waiting on reservation lock owner PID {blockerPid}.");
    }

    private static async Task ExecuteReservationCleanupAsync(BookingPostgresTestHarness harness, Guid reservationId)
    {
        await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE booking.reservations SET status = 2 WHERE id = @id AND status = 0", connection);
        command.Parameters.AddWithValue("id", reservationId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private static async Task WaitForDatabaseTimeAsync(BookingPostgresTestHarness harness, DateTimeOffset instant)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new NpgsqlConnection(harness.Database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT clock_timestamp() >= @instant", connection);
            command.Parameters.AddWithValue("instant", instant);
            if ((bool)(await command.ExecuteScalarAsync())!) return;
            await Task.Delay(10);
        }
        throw new TimeoutException("PostgreSQL clock did not reach the prepared reservation expiry boundary.");
    }
}
