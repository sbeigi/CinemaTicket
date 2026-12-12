using System.Text.Json;
using Booking.Application;
using Booking.Infrastructure;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Application.Results;
using CinemaTicket.Infrastructure.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using Scheduling.Contracts;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Trait("Category", "Database")]
[Trait("Category", "Messaging")]
public sealed class BookingInboxBrokerFailureTests
{
    private static Uri Broker => new(Environment.GetEnvironmentVariable("Messaging__Uri")
        ?? throw new InvalidOperationException("Set Messaging__Uri to a dedicated RabbitMQ test broker."));

    [Fact]
    public async Task Consumer_database_failure_rolls_back_inbox_and_retry_commits_once()
    {
        await using var database = await CreateDatabaseAsync();
        var message = CreateMessage();
        await InsertOutboxAsync(database, message);
        var lockKey = Random.Shared.NextInt64(1, long.MaxValue);
        await using var blocker = new NpgsqlConnection(database.ConnectionString);
        await blocker.OpenAsync();
        await using (var acquire = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", blocker))
        {
            acquire.Parameters.AddWithValue("key", lockKey);
            await acquire.ExecuteNonQueryAsync();
        }
        await ExecuteAsync(database, $"""
            CREATE SEQUENCE booking.test_inventory_fail_once;
            CREATE FUNCTION booking.test_fail_first_inventory_insert() RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE attempt bigint;
            BEGIN
                IF NEW.screening_id = '{message.ScreeningId:D}'::uuid THEN
                    attempt := nextval('booking.test_inventory_fail_once');
                    IF attempt = 1 THEN
                        RAISE EXCEPTION 'injected one-shot inventory failure';
                    ELSIF attempt = 2 THEN
                        PERFORM pg_advisory_xact_lock({lockKey});
                    END IF;
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER test_fail_first_inventory_insert BEFORE INSERT ON booking.inventory_seats
                FOR EACH ROW EXECUTE FUNCTION booking.test_fail_first_inventory_insert();
            """);

        var endpoint = EndpointName();
        await using (var host = CreateHost(database, endpoint))
        {
            using var client = host.CreateClient();
            await WaitForBlockedInventoryInsertAsync(database, message.ScreeningId);
            Assert.Equal((0L, 0L), await ReadEffectCountsAsync(database, message));
            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", blocker);
            release.Parameters.AddWithValue("key", lockKey);
            Assert.True((bool)(await release.ExecuteScalarAsync())!);
            await UntilAsync(database, """
                SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages WHERE message_id = @id AND state = 'published')
                   AND EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id)
                   AND (SELECT last_value FROM booking.test_inventory_fail_once) >= 2
                """, message.MessageId);
            Assert.Equal((1L, 1L), await ReadEffectCountsAsync(database, message));
            Assert.True(await QueryAsync<bool>(database,
                "SELECT EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id AND processed_at_utc IS NOT NULL)",
                message.MessageId));
        }

        await ExecuteAsync(database, """
            DROP TRIGGER test_fail_first_inventory_insert ON booking.inventory_seats;
            DROP FUNCTION booking.test_fail_first_inventory_insert();
            DROP SEQUENCE booking.test_inventory_fail_once;
            """);
        await DeleteTopologyAsync(endpoint);
    }

    [Fact]
    public async Task Consumer_cancellation_during_blocked_inventory_write_rolls_back_then_retry_succeeds()
    {
        await using var database = await CreateDatabaseAsync();
        var message = CreateMessage();
        await InsertOutboxAsync(database, message);
        var endpoint = EndpointName();
        var lockKey = Random.Shared.NextInt64(1, long.MaxValue);
        await using var blocker = new NpgsqlConnection(database.ConnectionString);
        await blocker.OpenAsync();
        await using (var acquire = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", blocker))
        {
            acquire.Parameters.AddWithValue("key", lockKey);
            await acquire.ExecuteNonQueryAsync();
        }
        await ExecuteAsync(database, $"""
            CREATE FUNCTION booking.test_block_inventory_insert() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.screening_id = '{message.ScreeningId:D}'::uuid THEN
                    PERFORM pg_advisory_xact_lock({lockKey});
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER test_block_inventory_insert BEFORE INSERT ON booking.inventory_seats
                FOR EACH ROW EXECUTE FUNCTION booking.test_block_inventory_insert();
            """);

        var storeGate = new CancelFirstBookingEventStoreGate();
        await using (var host = CreateHost(database, endpoint, services =>
        {
            var original = services.Single(descriptor => descriptor.ServiceType == typeof(IBookingScreeningEventStore));
            services.Remove(original);
            services.AddScoped<IBookingScreeningEventStore>(provider => new CancelFirstBookingEventStore(
                (IBookingScreeningEventStore)original.ImplementationFactory!(provider), storeGate));
        }))
        {
            using var client = host.CreateClient();
            await storeGate.Started.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await WaitForBlockedInventoryInsertAsync(database, message.ScreeningId);
            storeGate.CancelFirstAttempt();
            await storeGate.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal((0L, 0L), await ReadEffectCountsAsync(database, message));

            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", blocker);
            release.Parameters.AddWithValue("key", lockKey);
            Assert.True((bool)(await release.ExecuteScalarAsync())!);
            await UntilAsync(database, """
                SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages WHERE message_id = @id AND state = 'published')
                   AND EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id AND processed_at_utc IS NOT NULL)
                """, message.MessageId);
            Assert.Equal((1L, 1L), await ReadEffectCountsAsync(database, message));
            Assert.True(storeGate.Calls >= 2, "Expected the broker to retry the canceled processing attempt.");
        }

        await ExecuteAsync(database, "DROP TRIGGER test_block_inventory_insert ON booking.inventory_seats; DROP FUNCTION booking.test_block_inventory_insert();");
        await DeleteTopologyAsync(endpoint);
    }

    [Fact]
    public async Task Consumer_failure_after_commit_is_retried_without_repeating_the_business_effect()
    {
        await using var database = await CreateDatabaseAsync();
        var message = CreateMessage();
        await InsertOutboxAsync(database, message);
        var endpoint = EndpointName();
        var afterCommit = new ThrowOnceAfterCommitBehavior();
        await using (var host = CreateHost(database, endpoint, services =>
            services.AddSingleton<IPipelineBehavior<ProcessScreeningCreatedCommand, Result<ScreeningEventProcessingOutcome>>>(afterCommit)))
        {
            using var client = host.CreateClient();
            await afterCommit.RetryObserved.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await UntilAsync(database, """
                SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages WHERE message_id = @id AND state = 'published')
                   AND EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id AND processed_at_utc IS NOT NULL)
                """, message.MessageId);

            Assert.Equal(2, afterCommit.Dispatches);
            Assert.Equal((1L, 1L), await ReadEffectCountsAsync(database, message));
        }

        await DeleteTopologyAsync(endpoint);
    }

    [Fact]
    public async Task Poison_contract_is_routed_to_error_queue_and_does_not_block_valid_event()
    {
        await using var database = await CreateDatabaseAsync();
        var endpoint = EndpointName();
        var exchange = $"{endpoint}-events";
        await using (var host = CreateHost(database, endpoint, services => services.AddSingleton(
            new OutboxRoute("Scheduling.UnknownEvent", 999, new Uri($"exchange:{exchange}")))))
        {
            using var client = host.CreateClient();
            var poisonId = Guid.NewGuid();
            await InsertOutboxAsync(database, "Scheduling.UnknownEvent", 999, poisonId, Guid.NewGuid(), "{}");

            await WaitForQueueMessageAsync($"{endpoint}_error");
            var valid = CreateMessage();
            await InsertOutboxAsync(database, valid);
            await UntilAsync(database, """
                SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages WHERE message_id = @id AND state = 'published')
                   AND EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id)
                """, valid.MessageId);
            Assert.Equal((1L, 1L), await ReadEffectCountsAsync(database, valid));
            Assert.True(await QueueMessageCountAsync($"{endpoint}_error") >= 1);
        }

        await DeleteTopologyAsync(endpoint);
    }

    [Fact]
    public async Task Broker_inventory_initialization_preserves_a_manually_created_hold()
    {
        await using var database = await CreateDatabaseAsync();
        var endpoint = EndpointName();
        var message = CreateMessage();

        await using (var manual = new BookingPostgresTestHarness(database))
        {
            await manual.MigrateAsync();
            await SeedSchedulingSnapshotAsync(database, message);
            using var initialized = await manual.InitializeAsync(message.ScreeningId);
            Assert.True(initialized.IsSuccessStatusCode);
            using var reservation = await manual.ReserveAsync(message.ScreeningId, "broker-hold-actor", message.Seats.Select(seat => seat.SeatId).ToArray());
            Assert.Equal(System.Net.HttpStatusCode.Created, reservation.StatusCode);
            await InsertOutboxAsync(database, message);
        }

        await using (var host = CreateHost(database, endpoint))
        {
            using var client = host.CreateClient();
            await UntilAsync(database, """
                SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages WHERE message_id = @id AND state = 'published')
                   AND EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id)
                """, message.MessageId);
            var hold = await QueryAsync<(int Availability, int ReservationStatus)>(database, """
                SELECT seats.availability, reservations.status
                FROM booking.inventory_seats seats
                JOIN booking.reservations reservations ON reservations.id = seats.current_reservation_id
                WHERE seats.screening_id = @id AND seats.seat_id = @seat
                """, message.ScreeningId, message.Seats[0].SeatId);
            Assert.Equal((1, 0), hold);
            Assert.Equal((1L, 1L), await ReadEffectCountsAsync(database, message));
        }

        await DeleteTopologyAsync(endpoint);
    }

    private static async Task<CatalogPostgresFixture> CreateDatabaseAsync()
    {
        var database = new CatalogPostgresFixture();
        await database.InitializeAsync();
        await using var harness = new BookingPostgresTestHarness(database);
        await harness.MigrateAsync();
        return database;
    }

    private static WebApplicationFactory<Program> CreateHost(CatalogPostgresFixture database, string endpoint,
        Action<IServiceCollection>? customize = null) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Production");
        builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole());
        builder.UseSetting("ConnectionStrings:Catalog", database.ConnectionString);
        builder.UseSetting("ConnectionStrings:Scheduling", database.ConnectionString);
        builder.UseSetting("ConnectionStrings:Booking", database.ConnectionString);
        builder.UseSetting("Messaging:Enabled", "true");
        builder.UseSetting("Messaging:Uri", Broker.AbsoluteUri);
        builder.UseSetting("Messaging:EndpointName", endpoint);
        builder.UseSetting("Messaging:PollSeconds", "1");
        builder.UseSetting("Messaging:PublishTimeoutSeconds", "2");
        if (customize is not null)
            builder.ConfigureTestServices(customize);
    });

    private static ScreeningCreatedV1 CreateMessage()
    {
        var now = DateTimeOffset.UtcNow;
        var occurred = new DateTimeOffset(now.Ticks - now.Ticks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
        var seat = new ScreeningSeatSnapshot(Guid.NewGuid(), "A1", 1, 1, "Standard");
        var screeningId = Guid.NewGuid();
        return new ScreeningCreatedV1(Guid.NewGuid(), occurred, screeningId, null, screeningId, 1, [seat]);
    }

    private static async Task SeedSchedulingSnapshotAsync(CatalogPostgresFixture database, ScreeningCreatedV1 message)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scheduling.screenings (id, cinema_id, auditorium_id, movie_id, starts_at_utc, layout_version)
            VALUES (@screening, @cinema, @auditorium, @movie, clock_timestamp() + interval '1 day', 1);
            INSERT INTO scheduling.screening_seats (screening_id, seat_id, number, row_number, position, category)
            VALUES (@screening, @seat, 'A1', 1, 1, 'Standard');
            """, connection);
        command.Parameters.AddWithValue("screening", message.ScreeningId);
        command.Parameters.AddWithValue("seat", message.Seats[0].SeatId);
        command.Parameters.AddWithValue("cinema", Guid.NewGuid());
        command.Parameters.AddWithValue("auditorium", Guid.NewGuid());
        command.Parameters.AddWithValue("movie", Guid.NewGuid());
        await command.ExecuteNonQueryAsync();
    }

    private static async Task InsertOutboxAsync(CatalogPostgresFixture database, ScreeningCreatedV1 message)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scheduling.outbox_messages
                (message_id, event_type, contract_version, payload, occurred_at_utc, correlation_id,
                 state, attempt_count, next_attempt_at_utc, fencing_token)
            VALUES (@id, @type, 1, @payload::jsonb, @occurred, @correlation,
                    'pending', 0, clock_timestamp(), 0)
            """, connection);
        command.Parameters.AddWithValue("id", message.MessageId);
        command.Parameters.AddWithValue("type", message.EventType);
        command.Parameters.AddWithValue("payload", JsonSerializer.Serialize(message, JsonSerializerOptions.Web));
        command.Parameters.AddWithValue("occurred", message.OccurredAtUtc);
        command.Parameters.AddWithValue("correlation", message.CorrelationId!.Value);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task InsertOutboxAsync(CatalogPostgresFixture database, string eventType, int version,
        Guid messageId, Guid correlationId, string payload)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scheduling.outbox_messages
                (message_id, event_type, contract_version, payload, occurred_at_utc, correlation_id,
                 state, attempt_count, next_attempt_at_utc, fencing_token)
            VALUES (@id, @type, @version, @payload::jsonb, clock_timestamp(), @correlation,
                    'pending', 0, clock_timestamp(), 0)
            """, connection);
        command.Parameters.AddWithValue("id", messageId);
        command.Parameters.AddWithValue("type", eventType);
        command.Parameters.AddWithValue("version", version);
        command.Parameters.AddWithValue("payload", payload);
        command.Parameters.AddWithValue("correlation", correlationId);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<(long Inbox, long Seats)> ReadEffectCountsAsync(CatalogPostgresFixture database, ScreeningCreatedV1 message)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT (SELECT count(*) FROM booking.inbox_messages WHERE message_id = @message),
                   (SELECT count(*) FROM booking.inventory_seats WHERE screening_id = @screening)
            """, connection);
        command.Parameters.AddWithValue("message", message.MessageId);
        command.Parameters.AddWithValue("screening", message.ScreeningId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetInt64(0), reader.GetInt64(1));
    }

    private static async Task<T> QueryAsync<T>(CatalogPostgresFixture database, string sql, Guid id, Guid? seatId = null)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        if (seatId.HasValue)
            command.Parameters.AddWithValue("seat", seatId.Value);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        if (typeof(T) == typeof(bool))
            return (T)(object)reader.GetBoolean(0);
        if (typeof(T) == typeof((int, int)))
            return (T)(object)(reader.GetInt32(0), reader.GetInt32(1));
        throw new NotSupportedException($"Unsupported query result type: {typeof(T)}");
    }

    private static async Task UntilAsync(CatalogPostgresFixture database, string sql, Guid messageId)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (!await QueryExistsAsync(database, sql, messageId, timeout.Token))
            await timer.WaitForNextTickAsync(timeout.Token);
    }

    private static async Task<bool> QueryExistsAsync(CatalogPostgresFixture database, string sql, Guid id, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (bool)(await command.ExecuteScalarAsync(token))!;
    }

    private static async Task ExecuteAsync(CatalogPostgresFixture database, string sql)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task WaitForBlockedInventoryInsertAsync(CatalogPostgresFixture database, Guid screeningId)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
        while (true)
        {
            await using var connection = new NpgsqlConnection(database.ConnectionString);
            await connection.OpenAsync(timeout.Token);
            await using var command = new NpgsqlCommand("""
                SELECT EXISTS (SELECT 1 FROM pg_stat_activity
                WHERE datname = current_database() AND wait_event_type = 'Lock' AND wait_event = 'advisory'
                  AND lower(query) LIKE '%inventory_seats%')
                """, connection);
            if ((bool)(await command.ExecuteScalarAsync(timeout.Token))!)
                return;
            await timer.WaitForNextTickAsync(timeout.Token);
        }
    }

    private static async Task WaitForQueueMessageAsync(string queue)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (await QueueMessageCountAsync(queue, timeout.Token) == 0)
            await timer.WaitForNextTickAsync(timeout.Token);
    }

    private static async Task<uint> QueueMessageCountAsync(string queue, CancellationToken token = default)
    {
        var factory = new ConnectionFactory { Uri = Broker };
        await using var connection = await factory.CreateConnectionAsync(token);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
        try
        {
            var result = await channel.QueueDeclarePassiveAsync(queue, cancellationToken: token);
            return result.MessageCount;
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException exception) when (exception.ShutdownReason?.ReplyCode == 404)
        {
            return 0;
        }
    }

    private static async Task DeleteTopologyAsync(string endpoint)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var factory = new ConnectionFactory { Uri = Broker };
        await using var connection = await factory.CreateConnectionAsync(timeout.Token);
        foreach (var queue in new[] { endpoint, $"{endpoint}_error", $"{endpoint}_skipped" })
        {
            await using var channel = await connection.CreateChannelAsync(cancellationToken: timeout.Token);
            try { await channel.QueueDeleteAsync(queue, cancellationToken: timeout.Token); }
            catch (RabbitMQ.Client.Exceptions.OperationInterruptedException exception) when (exception.ShutdownReason?.ReplyCode == 404) { }
        }
        foreach (var exchange in new[] { endpoint, $"{endpoint}-events", $"{endpoint}_error", $"{endpoint}_skipped" })
        {
            await using var channel = await connection.CreateChannelAsync(cancellationToken: timeout.Token);
            try { await channel.ExchangeDeleteAsync(exchange, cancellationToken: timeout.Token); }
            catch (RabbitMQ.Client.Exceptions.OperationInterruptedException exception) when (exception.ShutdownReason?.ReplyCode == 404) { }
        }
    }

    private static string EndpointName() => $"cinematicket-inbox-{Guid.NewGuid():N}";

    private sealed class ThrowOnceAfterCommitBehavior : IPipelineBehavior<ProcessScreeningCreatedCommand, Result<ScreeningEventProcessingOutcome>>
    {
        private int _remaining = 1;
        private int _dispatches;
        public int Dispatches => Volatile.Read(ref _dispatches);
        public TaskCompletionSource RetryObserved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<Result<ScreeningEventProcessingOutcome>> HandleAsync(ProcessScreeningCreatedCommand request,
            RequestHandlerDelegate<Result<ScreeningEventProcessingOutcome>> next, CancellationToken cancellationToken)
        {
            var result = await next();
            var dispatch = Interlocked.Increment(ref _dispatches);
            if (result.IsSuccess && Interlocked.Exchange(ref _remaining, 0) == 1)
            {
                throw new InvalidOperationException("Injected after-commit consumer failure.");
            }
            if (dispatch >= 2)
                RetryObserved.TrySetResult();
            return result;
        }
    }

    private sealed class CancelFirstBookingEventStore(IBookingScreeningEventStore inner, CancelFirstBookingEventStoreGate gate) : IBookingScreeningEventStore
    {
        public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync(ScreeningCreatedV1 message, CancellationToken token)
        {
            Interlocked.Increment(ref gate.Calls);
            if (Interlocked.Exchange(ref gate.FirstPending, 0) == 1)
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, gate.FirstAttempt.Token);
                gate.Started.TrySetResult();
                try
                {
                    return await inner.ProcessAsync(message, linked.Token);
                }
                catch (OperationCanceledException) when (gate.FirstAttempt.IsCancellationRequested)
                {
                    gate.Cancelled.TrySetResult();
                    throw;
                }
            }

            return await inner.ProcessAsync(message, token);
        }

    }

    private sealed class CancelFirstBookingEventStoreGate
    {
        public int FirstPending = 1;
        public int Calls;
        public CancellationTokenSource FirstAttempt { get; } = new();
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void CancelFirstAttempt() => FirstAttempt.Cancel();
    }

}
