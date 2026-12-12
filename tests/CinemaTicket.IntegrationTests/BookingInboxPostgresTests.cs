using Booking.Application;
using Booking.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scheduling.Contracts;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class BookingInboxPostgresTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Concurrent_duplicate_delivery_creates_one_inbox_marker_and_one_inventory()
    {
        await using var harness = new BookingPostgresTestHarness(fixture);
        await harness.MigrateAsync();
        var message = CreateMessage();
        var lockKey = Random.Shared.NextInt64(1, long.MaxValue);
        await using var blocker = new NpgsqlConnection(fixture.ConnectionString);
        await blocker.OpenAsync();
        await using (var acquire = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", blocker))
        {
            acquire.Parameters.AddWithValue("key", lockKey);
            await acquire.ExecuteNonQueryAsync();
        }
        await ExecuteBookingSqlAsync($"""
            CREATE FUNCTION booking.test_hold_inbox_insert() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.message_id = '{message.MessageId:D}'::uuid THEN
                    PERFORM pg_advisory_xact_lock({lockKey});
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER test_hold_inbox_insert AFTER INSERT ON booking.inbox_messages
                FOR EACH ROW EXECUTE FUNCTION booking.test_hold_inbox_insert();
            """);

        Task<CinemaTicket.Application.Results.Result<ScreeningEventProcessingOutcome>>? first = null;
        Task<CinemaTicket.Application.Results.Result<ScreeningEventProcessingOutcome>>? second = null;
        try
        {
            first = ProcessInNewScopeAsync(harness, message);
            await WaitForInboxLockWaitersAsync(1, 0);
            second = ProcessInNewScopeAsync(harness, message);
            await WaitForInboxLockWaitersAsync(1, 1);
            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", blocker);
            release.Parameters.AddWithValue("key", lockKey);
            Assert.True((bool)(await release.ExecuteScalarAsync())!);
        }
        finally
        {
            if (first is not null || second is not null)
            {
                await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", blocker);
                release.Parameters.AddWithValue("key", lockKey);
                await release.ExecuteNonQueryAsync();
            }
            await ExecuteBookingSqlAsync("DROP TRIGGER IF EXISTS test_hold_inbox_insert ON booking.inbox_messages; DROP FUNCTION IF EXISTS booking.test_hold_inbox_insert();");
        }

        var outcomes = await Task.WhenAll(first!, second!);

        Assert.Equal(1, outcomes.Count(outcome => outcome.IsSuccess && outcome.Value == ScreeningEventProcessingOutcome.Applied));
        Assert.Equal(1, outcomes.Count(outcome => outcome.IsSuccess && outcome.Value == ScreeningEventProcessingOutcome.Duplicate));
        Assert.Equal((1L, 1L, message.Seats.Count),
            await ReadMessageAndInventoryCountsAsync(message.MessageId, message.ScreeningId));
    }

    [Fact]
    public async Task Failed_inventory_insert_rolls_back_inbox_marker_and_redelivery_succeeds()
    {
        await using var harness = new BookingPostgresTestHarness(fixture);
        await harness.MigrateAsync();
        var message = CreateMessage();
        await ExecuteBookingSqlAsync("""
            CREATE FUNCTION booking.fail_test_inventory_insert() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'injected test inventory failure'; END
            $$;
            CREATE TRIGGER fail_test_inventory_insert BEFORE INSERT ON booking.inventory_seats
            FOR EACH ROW EXECUTE FUNCTION booking.fail_test_inventory_insert();
            """);
        try
        {
            var failure = await Assert.ThrowsAsync<DbUpdateException>(() => ProcessInNewScopeAsync(harness, message));
            Assert.Equal(PostgresErrorCodes.RaiseException,
                FindPostgresException(failure).SqlState);
            Assert.Equal((0L, 0L, 0L),
                await ReadMessageAndInventoryCountsAsync(message.MessageId, message.ScreeningId));
        }
        finally
        {
            await ExecuteBookingSqlAsync("""
                DROP TRIGGER fail_test_inventory_insert ON booking.inventory_seats;
                DROP FUNCTION booking.fail_test_inventory_insert();
                """);
        }

        var replay = await ProcessInNewScopeAsync(harness, message);
        Assert.True(replay.IsSuccess);
        Assert.Equal(ScreeningEventProcessingOutcome.Applied, replay.Value);
        Assert.Equal((1L, 1L, message.Seats.Count),
            await ReadMessageAndInventoryCountsAsync(message.MessageId, message.ScreeningId));
    }

    [Fact]
    public async Task Reused_message_identity_with_a_conflicting_snapshot_is_rejected()
    {
        await using var harness = new BookingPostgresTestHarness(fixture);
        await harness.MigrateAsync();
        var message = CreateMessage();
        var original = await ProcessInNewScopeAsync(harness, message);
        Assert.True(original.IsSuccess);

        var conflicting = new ScreeningCreatedV1(message.MessageId, message.OccurredAtUtc,
            message.CorrelationId, message.CausationId, message.ScreeningId, message.LayoutVersion,
            [message.Seats[0] with { Category = "VIP" }]);
        var replay = await ProcessInNewScopeAsync(harness, conflicting);

        Assert.True(replay.IsFailure);
        Assert.Equal("Booking.Inbox.IdentityConflict", replay.Error?.Code);
        Assert.Equal((1L, 1L, message.Seats.Count),
            await ReadMessageAndInventoryCountsAsync(message.MessageId, message.ScreeningId));
    }

    private static async Task<CinemaTicket.Application.Results.Result<ScreeningEventProcessingOutcome>>
        ProcessInNewScopeAsync(BookingPostgresTestHarness harness, ScreeningCreatedV1 message)
    {
        await using var scope = harness.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IBookingScreeningEventStore>();
        return await store.ProcessAsync(message, default);
    }

    private static ScreeningCreatedV1 CreateMessage()
    {
        var seatIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var seats = new[]
        {
            new ScreeningSeatSnapshot(seatIds[0], "A1", 1, 1, "Standard"),
            new ScreeningSeatSnapshot(seatIds[1], "A2", 1, 2, "Standard")
        };
        return new ScreeningCreatedV1(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), null,
            Guid.NewGuid(), 1, seats);
    }

    private async Task<(long Inbox, long Inventories, long Seats)> ReadMessageAndInventoryCountsAsync(
        Guid messageId, Guid screeningId)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT (SELECT count(*) FROM booking.inbox_messages WHERE message_id = @message),
                   (SELECT count(*) FROM booking.screening_inventories WHERE screening_id = @screening),
                   (SELECT count(*) FROM booking.inventory_seats WHERE screening_id = @screening)
            """, connection);
        command.Parameters.AddWithValue("message", messageId);
        command.Parameters.AddWithValue("screening", screeningId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
    }

    private async Task ExecuteBookingSqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task WaitForInboxLockWaitersAsync(int advisory, int transaction)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
        while (true)
        {
            await using var connection = new NpgsqlConnection(fixture.ConnectionString);
            await connection.OpenAsync(timeout.Token);
            await using var command = new NpgsqlCommand("""
                SELECT count(*) FILTER (WHERE wait_event = 'advisory'),
                       count(*) FILTER (WHERE wait_event = 'transactionid')
                FROM pg_stat_activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                  AND lower(query) LIKE '%insert into booking.inbox_messages%'
                """, connection);
            await using var reader = await command.ExecuteReaderAsync(timeout.Token);
            Assert.True(await reader.ReadAsync(timeout.Token));
            if (reader.GetInt64(0) == advisory && reader.GetInt64(1) == transaction)
                return;
            await reader.DisposeAsync();
            await timer.WaitForNextTickAsync(timeout.Token);
        }
    }

    private static PostgresException FindPostgresException(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
                return postgres;
        }

        throw new Xunit.Sdk.XunitException($"Expected a wrapped PostgreSQL exception; got {exception.GetType().Name}.");
    }
}
