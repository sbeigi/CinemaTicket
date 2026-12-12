using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Booking.Application;
using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.Movies;
using Catalog.Domain.ValueObjects;
using CinemaTicket.Application.Results;
using CinemaTicket.Infrastructure.Messaging;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Scheduling.Application;
using Scheduling.Contracts;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Trait("Category", "Database")]
[Trait("Category", "Messaging")]
public sealed class OutboxDeliveryRecoveryTests : IAsyncLifetime
{
    private readonly CatalogPostgresFixture _database = new();
    private readonly string _endpoint = $"cinematicket-recovery-{Guid.NewGuid():N}";
    private static Uri Broker => new(Environment.GetEnvironmentVariable("Messaging__Uri")
        ?? throw new InvalidOperationException("Set Messaging__Uri to a dedicated RabbitMQ test broker."));

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await using var harness = new BookingPostgresTestHarness(_database);
        await harness.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var factory = new ConnectionFactory { Uri = Broker };
            await using var connection = await factory.CreateConnectionAsync(timeout.Token);
            foreach (var queue in new[] { _endpoint, $"{_endpoint}_error", $"{_endpoint}_skipped", $"{_endpoint}-reservation-events" })
                await DeleteAsync(channel => channel.QueueDeleteAsync(queue, cancellationToken: timeout.Token));
            foreach (var exchange in new[] { _endpoint, $"{_endpoint}-events", $"{_endpoint}-unbound",
                $"{_endpoint}_error", $"{_endpoint}_skipped", $"{_endpoint}-reservation-events" })
                await DeleteAsync(channel => channel.ExchangeDeleteAsync(exchange, cancellationToken: timeout.Token));

            async Task DeleteAsync(Func<IChannel, Task> delete)
            {
                await using var channel = await connection.CreateChannelAsync(cancellationToken: timeout.Token);
                try { await delete(channel); }
                catch (OperationInterruptedException error) when (error.ShutdownReason?.ReplyCode == 404) { }
            }
        }
        finally
        {
            await _database.DisposeAsync();
        }
    }

    [Fact]
    public async Task Unreachable_broker_preserves_the_message_until_connectivity_returns()
    {
        await using var relay = new BrokerRelay(Broker);
        await using var host = CreateHost(relay.Address);
        using var client = host.CreateClient();
        var message = await CreateScreeningAsync(client);

        await UntilAsync("""
            SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages
                WHERE message_id = @id AND state = 'pending' AND attempt_count >= 1 AND last_failure IS NOT NULL)
            """, message.MessageId);
        Assert.False(await InboxExistsAsync(message.MessageId));

        relay.Connect();
        await RequireDeliveredAsync(message);
    }

    [Fact]
    public async Task Completion_write_failure_and_host_restart_repeat_publication_with_the_original_identity()
    {
        var message = await InsertAsync();
        await ExecuteAsync("""
            CREATE SEQUENCE scheduling.completion_failure_probe;
            CREATE FUNCTION scheduling.fail_first_completion() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.state = 'published' THEN
                    PERFORM nextval('scheduling.completion_failure_probe');
                    RAISE EXCEPTION 'injected database completion failure';
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER fail_first_completion BEFORE UPDATE ON scheduling.outbox_messages
                FOR EACH ROW EXECUTE FUNCTION scheduling.fail_first_completion();
            """);

        await using (var first = CreateHost(Broker))
        {
            using var client = first.CreateClient();
            await UntilAsync("SELECT EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id)", message.MessageId);
            await UntilAsync("SELECT is_called FROM scheduling.completion_failure_probe", message.MessageId);
            Assert.Equal("processing", await ReadStateAsync(message.MessageId));
        }

        var originalInventory = await QueryAsync<string>(
            "SELECT xmin::text FROM booking.screening_inventories WHERE screening_id = @id", message.ScreeningId);
        var previousAttempts = await QueryAsync<int>("SELECT attempt_count FROM scheduling.outbox_messages WHERE message_id = @id", message.MessageId);
        await ExecuteAsync("DROP TRIGGER fail_first_completion ON scheduling.outbox_messages");
        await ExpireAsync(message.MessageId);
        var repeatedPublish = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var duplicateConsumed = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var second = CreateHost(Broker, services =>
        {
            services.AddScoped<RabbitMqOutboxTransport>();
            services.Replace(ServiceDescriptor.Scoped<IOutboxTransport>(provider =>
                new ObservedTransport(provider.GetRequiredService<RabbitMqOutboxTransport>(), repeatedPublish)));
            var original = services.Single(service => service.ServiceType == typeof(IBookingScreeningEventStore));
            services.Replace(ServiceDescriptor.Scoped<IBookingScreeningEventStore>(provider =>
                new ObservedInbox((IBookingScreeningEventStore)original.ImplementationFactory!(provider), duplicateConsumed)));
        });
        using var secondClient = second.CreateClient();
        Assert.Equal(message.MessageId, await repeatedPublish.Task.WaitAsync(TimeSpan.FromSeconds(25)));
        Assert.Equal(message.MessageId, await duplicateConsumed.Task.WaitAsync(TimeSpan.FromSeconds(25)));
        await RequireDeliveredAsync(message);
        Assert.Equal(previousAttempts + 1, await QueryAsync<int>("SELECT attempt_count FROM scheduling.outbox_messages WHERE message_id = @id", message.MessageId));
        Assert.Equal(originalInventory, await QueryAsync<string>(
            "SELECT xmin::text FROM booking.screening_inventories WHERE screening_id = @id", message.ScreeningId));
    }

    [Fact]
    public async Task Cutting_the_broker_connection_after_consumer_commit_forces_broker_redelivery()
    {
        var message = await InsertAsync();
        var committed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var relay = new BrokerRelay(Broker);
        relay.Connect();
        await using (var first = CreateHost(relay.Address, services =>
        {
            var original = services.Single(service => service.ServiceType == typeof(IBookingScreeningEventStore));
            services.Replace(ServiceDescriptor.Scoped<IBookingScreeningEventStore>(provider =>
                new HoldAfterCommitInbox((IBookingScreeningEventStore)original.ImplementationFactory!(provider), committed, release)));
        }))
        {
            using var client = first.CreateClient();
            try
            {
                await committed.Task.WaitAsync(TimeSpan.FromSeconds(25));
                await UntilAsync("SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages WHERE message_id = @id AND state = 'published')", message.MessageId);
                Assert.True(await InboxExistsAsync(message.MessageId));
                await relay.DisposeAsync();
            }
            finally
            {
                release.TrySetResult();
            }
        }

        var originalInventory = await QueryAsync<string>(
            "SELECT xmin::text FROM booking.screening_inventories WHERE screening_id = @id", message.ScreeningId);
        var observer = new RedeliveryObserver(message.MessageId);
        var duplicate = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var second = CreateHost(Broker, services =>
        {
            services.AddConsumeObserver(_ => observer);
            var original = services.Single(service => service.ServiceType == typeof(IBookingScreeningEventStore));
            services.Replace(ServiceDescriptor.Scoped<IBookingScreeningEventStore>(provider =>
                new ObservedInbox((IBookingScreeningEventStore)original.ImplementationFactory!(provider), duplicate)));
        });
        using var secondClient = second.CreateClient();
        Assert.True(await observer.Redelivered.Task.WaitAsync(TimeSpan.FromSeconds(25)));
        Assert.Equal(message.MessageId, await duplicate.Task.WaitAsync(TimeSpan.FromSeconds(25)));
        Assert.Equal(originalInventory, await QueryAsync<string>(
            "SELECT xmin::text FROM booking.screening_inventories WHERE screening_id = @id", message.ScreeningId));
    }

    [Fact]
    public async Task Shutdown_cancels_an_in_flight_publish_and_restart_recovers_its_claim()
    {
        var message = await InsertAsync();
        var blocked = new CancellableTransport();
        await using (var first = CreateHost(Broker, services =>
            services.Replace(ServiceDescriptor.Singleton<IOutboxTransport>(blocked))))
        {
            using var client = first.CreateClient();
            await WaitForBusAsync(first.Services);
            Assert.Equal(message.MessageId, await blocked.Claimed.Task.WaitAsync(TimeSpan.FromSeconds(25)));
        }

        await blocked.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("processing", await ReadStateAsync(message.MessageId));
        Assert.False(await InboxExistsAsync(message.MessageId));
        await ExpireAsync(message.MessageId);

        await using var second = CreateHost(Broker);
        using var secondClient = second.CreateClient();
        await RequireDeliveredAsync(message);
    }

    [Fact]
    public async Task A_newer_message_can_reach_booking_before_an_older_message_waiting_to_retry()
    {
        var earlier = await InsertAsync(TimeSpan.FromHours(1));
        var later = await InsertAsync();
        await using var host = CreateHost(Broker);
        using var client = host.CreateClient();
        await RequireDeliveredAsync(later);
        Assert.False(await InboxExistsAsync(earlier.MessageId));

        await ExecuteAsync("UPDATE scheduling.outbox_messages SET next_attempt_at_utc = clock_timestamp() WHERE message_id = @id",
            earlier.MessageId);
        await RequireDeliveredAsync(earlier);
    }

    [Fact]
    public async Task Mandatory_publish_to_an_unbound_exchange_is_rejected_and_remains_retryable()
    {
        var message = await InsertAsync();
        await using var host = CreateHost(Broker, services =>
        {
            services.RemoveAll<OutboxRoute>();
            services.AddSingleton(new OutboxRoute(ScreeningCreatedV1.LogicalEventType, 1, new Uri($"exchange:{_endpoint}-unbound")));
        });
        using var client = host.CreateClient();
        await UntilAsync("""
            SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages
                WHERE message_id = @id AND state = 'pending' AND last_failure = 'broker-rejected')
            """, message.MessageId);
        Assert.False(await InboxExistsAsync(message.MessageId));
    }

    [Fact]
    public async Task Two_host_publishers_claim_and_confirm_the_same_backlog_using_distinct_owners()
    {
        var gate = new PublisherGate();
        void InstallPublisher(IServiceCollection services)
        {
            services.AddScoped<RabbitMqOutboxTransport>();
            services.Replace(ServiceDescriptor.Scoped<IOutboxTransport>(provider =>
                new CoordinatedTransport(provider.GetRequiredService<RabbitMqOutboxTransport>(), gate)));
        }

        await using var first = CreateHost(Broker, InstallPublisher, batchSize: 1);
        await using var second = CreateHost(Broker, InstallPublisher, batchSize: 1);
        using var firstClient = first.CreateClient();
        using var secondClient = second.CreateClient();
        await WaitForBusAsync(first.Services);
        await WaitForBusAsync(second.Services);
        var messages = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => InsertAsync()));

        await gate.TwoOwners.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Task.WhenAll(messages.Select(RequireDeliveredAsync));
        Assert.Equal(2, gate.Owners.Count);
        Assert.Equal(8L, await QueryAsync<long>("SELECT count(*) FROM scheduling.outbox_messages WHERE state = 'published' AND attempt_count = 1", Guid.Empty));
    }

    [Fact]
    public async Task A_reservation_event_is_confirmed_into_the_durable_booking_queue_with_its_original_id()
    {
        await using var host = CreateHost(Broker);
        using var client = host.CreateClient();
        var screening = await CreateScreeningAsync(client);
        await RequireDeliveredAsync(screening);
        using var reserve = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/booking/screenings/{screening.ScreeningId}/reservations");
        reserve.Headers.Add("X-Actor-Id", "phase03-reservation");
        reserve.Headers.Add("Idempotency-Key", "phase03-booking-message");
        reserve.Content = JsonContent.Create(new { seatIds = screening.Seats.Select(seat => seat.SeatId) });
        using var response = await client.SendAsync(reserve);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = await QueryAsync<Guid>("SELECT message_id FROM booking.outbox_messages WHERE event_type = 'Booking.ReservationCreated'", Guid.Empty);
        await UntilAsync("SELECT EXISTS (SELECT 1 FROM booking.outbox_messages WHERE message_id = @id AND state = 'published')", id);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var factory = new ConnectionFactory { Uri = Broker };
        await using var connection = await factory.CreateConnectionAsync(timeout.Token);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: timeout.Token);
        var queue = $"{_endpoint}-reservation-events";
        var result = await channel.BasicGetAsync(queue, autoAck: true, cancellationToken: timeout.Token);
        Assert.NotNull(result);
        Assert.True(result.BasicProperties.Persistent);
        Assert.Equal(id, Guid.Parse(result.BasicProperties.MessageId!));
    }

    [Fact]
    public async Task Concurrent_broker_deliveries_share_one_inbox_effect_and_conflicting_identity_fails()
    {
        var probe = new ConcurrentInboxProbe();
        await using var host = CreateHost(Broker, services =>
        {
            var original = services.Single(service => service.ServiceType == typeof(IBookingScreeningEventStore));
            services.Replace(ServiceDescriptor.Scoped<IBookingScreeningEventStore>(provider =>
                new CoordinatedInbox((IBookingScreeningEventStore)original.ImplementationFactory!(provider), probe)));
        });
        using var client = host.CreateClient();
        await WaitForBusAsync(host.Services);
        var message = CreateMessage();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using var scope = host.Services.CreateAsyncScope();
        var transport = scope.ServiceProvider.GetRequiredService<IOutboxTransport>();
        var claim = ToClaim(message);
        await Task.WhenAll(transport.PublishAsync(claim, timeout.Token), transport.PublishAsync(claim, timeout.Token));
        await probe.DuplicateObserved.Task.WaitAsync(timeout.Token);
        Assert.Equal(2, probe.Arrivals);

        var conflicting = new ScreeningCreatedV1(message.MessageId, message.OccurredAtUtc, message.CorrelationId,
            message.CausationId, message.ScreeningId, message.LayoutVersion, [message.Seats[0] with { Category = "VIP" }]);
        await transport.PublishAsync(ToClaim(conflicting), timeout.Token);
        Assert.Equal("Booking.Inbox.IdentityConflict", await probe.FailureObserved.Task.WaitAsync(timeout.Token));
        var routed = await ReadErrorAsync(timeout.Token);
        Assert.Equal(message.MessageId, Guid.Parse(routed.BasicProperties.MessageId!));
        Assert.True(routed.BasicProperties.Headers!.ContainsKey("MT-Fault-ExceptionType"));
        Assert.Equal(1L, await QueryAsync<long>("SELECT count(*) FROM booking.inbox_messages WHERE message_id = @id", message.MessageId));
        Assert.Equal("Standard", await QueryAsync<string>("SELECT category FROM booking.inventory_seats WHERE screening_id = @id", message.ScreeningId));

        static OutboxClaim ToClaim(ScreeningCreatedV1 item) => new(item.MessageId, item.EventType,
            item.ContractVersion, JsonSerializer.Serialize(item, JsonSerializerOptions.Web), item.OccurredAtUtc,
            item.CorrelationId!.Value, item.CausationId, Guid.Empty, 0, 0);
    }

    [Fact]
    public async Task Exhausted_lease_requires_fenced_requeue_and_keeps_the_original_identity()
    {
        var message = await InsertAsync();
        await ExecuteAsync("""
            UPDATE scheduling.outbox_messages
            SET state = 'processing', attempt_count = 10, fencing_token = 10, lease_owner = gen_random_uuid(),
                lease_expires_at_utc = clock_timestamp() - interval '1 second'
            WHERE message_id = @id
            """, message.MessageId);
        var outbox = new PostgresOutbox(_database.ConnectionString, "scheduling");
        Assert.Empty(await outbox.ClaimAsync(Guid.NewGuid(), 1, TimeSpan.FromSeconds(30), default));
        Assert.Equal("failed", await ReadStateAsync(message.MessageId));
        Assert.False(await outbox.RequeueAsync(message.MessageId, 9, default));
        Assert.True(await outbox.RequeueAsync(message.MessageId, 10, default));
        Assert.False(await outbox.RequeueAsync(message.MessageId, 10, default));
        var claim = Assert.Single(await outbox.ClaimAsync(Guid.NewGuid(), 1, TimeSpan.FromSeconds(30), default));
        Assert.Equal((message.MessageId, 11L, 1), (claim.MessageId, claim.FencingToken, claim.AttemptCount));
    }

    [Fact]
    public async Task Cancelling_an_outbox_claim_waiting_on_a_database_lock_leaves_the_message_pending()
    {
        var message = await InsertAsync();
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var blocker = await connection.BeginTransactionAsync();
        await using var lockTable = new NpgsqlCommand("LOCK TABLE scheduling.outbox_messages IN ACCESS EXCLUSIVE MODE", connection, blocker);
        await lockTable.ExecuteNonQueryAsync();
        var storeConnection = new NpgsqlConnectionStringBuilder(_database.ConnectionString) { ApplicationName = _endpoint };
        var outbox = new PostgresOutbox(storeConnection.ConnectionString, "scheduling");
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var blocked = outbox.ClaimAsync(Guid.NewGuid(), 1, TimeSpan.FromSeconds(30), cancel.Token);
        await using (var wait = new NpgsqlConnection(_database.ConnectionString))
        {
            await wait.OpenAsync(cancel.Token);
            using var observe = new NpgsqlCommand("""
                SELECT EXISTS (SELECT 1 FROM pg_stat_activity
                    WHERE datname = current_database() AND application_name = @name AND wait_event_type = 'Lock')
                """, wait);
            observe.Parameters.AddWithValue("name", _endpoint);
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
            while (!(bool)(await observe.ExecuteScalarAsync(cancel.Token))!)
                await timer.WaitForNextTickAsync(cancel.Token);
        }
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await blocked);
        await blocker.RollbackAsync();
        Assert.Equal("pending", await ReadStateAsync(message.MessageId));
        var recovered = Assert.Single(await outbox.ClaimAsync(Guid.NewGuid(), 1, TimeSpan.FromSeconds(30), default));
        Assert.Equal((message.MessageId, 1), (recovered.MessageId, recovered.AttemptCount));

    }

    [Fact]
    public async Task Stopping_during_the_poll_interval_leaves_work_for_the_next_host()
    {
        var signal = new PollSignal();
        ScreeningCreatedV1 message;
        await using (var first = CreateHost(Broker, services =>
            services.Replace(ServiceDescriptor.Singleton<ILogger<OutboxPublisher>>(signal)), pollSeconds: 60))
        {
            using var client = first.CreateClient();
            await WaitForBusAsync(first.Services);
            await signal.Waits.Task.WaitAsync(TimeSpan.FromSeconds(15));
            message = await InsertAsync();

            var publisher = Assert.Single(first.Services.GetServices<IHostedService>().OfType<OutboxPublisher>());
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await publisher.StopAsync(timeout.Token);
            Assert.True(publisher.ExecuteTask!.IsCompleted);
            Assert.Equal("pending", await ReadStateAsync(message.MessageId));
        }

        await using var second = CreateHost(Broker);
        using var secondClient = second.CreateClient();
        await RequireDeliveredAsync(message);
    }

    private static async Task WaitForBusAsync(IServiceProvider services)
    {
        var bus = (IBusControl)services.GetRequiredService<IBus>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (bus.CheckHealth().Status != BusHealthStatus.Healthy)
            await timer.WaitForNextTickAsync(timeout.Token);
    }

    private async Task<BasicGetResult> ReadErrorAsync(CancellationToken token)
    {
        var factory = new ConnectionFactory { Uri = Broker };
        await using var connection = await factory.CreateConnectionAsync(token);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (await timer.WaitForNextTickAsync(token))
        {
            await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
            try
            {
                var result = await channel.BasicGetAsync($"{_endpoint}_error", autoAck: true, cancellationToken: token);
                if (result is not null)
                    return result;
            }
            catch (OperationInterruptedException error) when (error.ShutdownReason?.ReplyCode == 404) { }
        }
        throw new InvalidOperationException("Error queue observation stopped.");
    }

    private WebApplicationFactory<Program> CreateHost(Uri address, Action<IServiceCollection>? customize = null,
        int batchSize = 24, int pollSeconds = 1) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            // The recovery tests deliberately disconnect during shutdown. Keep the console sink for those diagnostics.
            builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole());
            builder.UseSetting("ConnectionStrings:Catalog", _database.ConnectionString);
            builder.UseSetting("Messaging:Enabled", "true");
            builder.UseSetting("Messaging:EndpointName", _endpoint);
            builder.UseSetting("Messaging:Uri", address.AbsoluteUri);
            builder.UseSetting("Messaging:BatchSize", batchSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.UseSetting("Messaging:PollSeconds", pollSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (customize is not null)
                builder.ConfigureTestServices(customize);
        });

    private async Task<ScreeningCreatedV1> CreateScreeningAsync(HttpClient client)
    {
        var now = DateTimeOffset.UtcNow;
        var cinema = Cinema.Create(CinemaId.New(), CinemaName.Create("Recovery Cinema"), Address.Create("Iran", "Tehran", "Road"), now);
        cinema.Activate();
        var auditorium = Auditorium.Create(AuditoriumId.New(), cinema.Id, AuditoriumName.Create("Recovery Hall"), now);
        auditorium.ConfigureLayout([new SeatSpecification(SeatId.New(), SeatNumber.Create("A1"), 1, 1, SeatType.Standard)], now);
        auditorium.Activate();
        var movie = Movie.Create(MovieId.New(), "Recovery Movie", TimeSpan.FromMinutes(90), "PG", null, now);
        movie.Activate();
        await using (var catalog = _database.CreateContext())
        {
            catalog.AddRange(cinema, auditorium, movie);
            await catalog.SaveChangesAsync();
        }

        using var response = await client.PostAsJsonAsync("/api/v1/scheduling/screenings",
            new CreateScreeningCommand(cinema.Id.Value, auditorium.Id.Value, movie.Id.Value, now.AddDays(1)));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var screening = await response.Content.ReadFromJsonAsync<ScreeningDto>();
        Assert.NotNull(screening);
        var payload = await QueryAsync<string>("SELECT payload::text FROM scheduling.outbox_messages WHERE correlation_id = @id", screening.Id);
        return JsonSerializer.Deserialize<ScreeningCreatedV1>(payload, JsonSerializerOptions.Web)!;
    }

    private static ScreeningCreatedV1 CreateMessage()
    {
        var id = Guid.NewGuid();
        var screening = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var occurredAt = new DateTimeOffset(now.Ticks - now.Ticks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
        return new ScreeningCreatedV1(id, occurredAt, screening, null, screening, 1,
            [new ScreeningSeatSnapshot(Guid.NewGuid(), "A1", 1, 1, "Standard")]);
    }

    private async Task<ScreeningCreatedV1> InsertAsync(TimeSpan delay = default)
    {
        var message = CreateMessage();
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scheduling.outbox_messages
                (message_id, event_type, contract_version, payload, occurred_at_utc, correlation_id,
                    state, attempt_count, next_attempt_at_utc, fencing_token)
            VALUES (@id, @type, 1, @payload::jsonb, @occurred, @correlation,
                'pending', 0, clock_timestamp() + @delay, 0)
            """, connection);
        command.Parameters.AddWithValue("id", message.MessageId);
        command.Parameters.AddWithValue("type", message.EventType);
        command.Parameters.AddWithValue("payload", JsonSerializer.Serialize(message, JsonSerializerOptions.Web));
        command.Parameters.AddWithValue("occurred", message.OccurredAtUtc);
        command.Parameters.AddWithValue("correlation", message.CorrelationId!.Value);
        command.Parameters.AddWithValue("delay", delay);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
        return message;
    }

    private async Task RequireDeliveredAsync(ScreeningCreatedV1 message)
    {
        await UntilAsync("""
            SELECT EXISTS (SELECT 1 FROM scheduling.outbox_messages WHERE message_id = @id AND state = 'published')
               AND EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id)
            """, message.MessageId);
        Assert.Equal(1L, await QueryAsync<long>("SELECT count(*) FROM booking.inventory_seats WHERE screening_id = @id",
            message.ScreeningId));
    }

    private Task<bool> InboxExistsAsync(Guid id) =>
        QueryAsync<bool>("SELECT EXISTS (SELECT 1 FROM booking.inbox_messages WHERE message_id = @id)", id);

    private Task<string> ReadStateAsync(Guid id) =>
        QueryAsync<string>("SELECT state FROM scheduling.outbox_messages WHERE message_id = @id", id);

    private Task ExpireAsync(Guid id) => ExecuteAsync("""
        UPDATE scheduling.outbox_messages SET lease_expires_at_utc = clock_timestamp() - interval '1 second'
        WHERE message_id = @id AND state = 'processing'
        """, id);

    private async Task UntilAsync(string sql, Guid id)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (!await QueryAsync<bool>(sql, id, timeout.Token))
            await timer.WaitForNextTickAsync(timeout.Token);
    }

    private async Task<T> QueryAsync<T>(string sql, Guid id, CancellationToken token = default)
    {
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (T)(await command.ExecuteScalarAsync(token))!;
    }

    private async Task ExecuteAsync(string sql, Guid? id = null)
    {
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        if (id.HasValue)
            command.Parameters.AddWithValue("id", id.Value);
        await command.ExecuteNonQueryAsync();
    }

    private sealed class ObservedTransport(RabbitMqOutboxTransport inner, TaskCompletionSource<Guid> confirmed) : IOutboxTransport
    {
        public async Task PublishAsync(OutboxClaim claim, CancellationToken token)
        {
            await inner.PublishAsync(claim, token);
            confirmed.TrySetResult(claim.MessageId);
        }
    }

    private sealed class PublisherGate
    {
        public System.Collections.Concurrent.ConcurrentDictionary<Guid, byte> Owners { get; } = new();
        public TaskCompletionSource TwoOwners { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class PollSignal : ILogger<OutboxPublisher>
    {
        public TaskCompletionSource Waits { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (eventId.Name == "OutboxPollDelay")
                Waits.TrySetResult();
        }
    }

    private sealed class CoordinatedTransport(RabbitMqOutboxTransport inner, PublisherGate gate) : IOutboxTransport
    {
        public async Task PublishAsync(OutboxClaim claim, CancellationToken token)
        {
            gate.Owners.TryAdd(claim.Owner, 0);
            if (gate.Owners.Count == 2)
                gate.TwoOwners.TrySetResult();
            await gate.TwoOwners.Task.WaitAsync(token);
            await inner.PublishAsync(claim, token);
        }
    }

    private sealed class ObservedInbox(IBookingScreeningEventStore inner, TaskCompletionSource<Guid> consumed)
        : IBookingScreeningEventStore
    {
        public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync(ScreeningCreatedV1 message, CancellationToken token)
        {
            var outcome = await inner.ProcessAsync(message, token);
            if (outcome.IsSuccess && outcome.Value == ScreeningEventProcessingOutcome.Duplicate)
                consumed.TrySetResult(message.MessageId);
            return outcome;
        }
    }

    private sealed class HoldAfterCommitInbox(IBookingScreeningEventStore inner, TaskCompletionSource committed,
        TaskCompletionSource release) : IBookingScreeningEventStore
    {
        public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync(ScreeningCreatedV1 message, CancellationToken token)
        {
            var result = await inner.ProcessAsync(message, token);
            if (result.IsSuccess)
            {
                committed.TrySetResult();
                await release.Task.WaitAsync(token);
            }
            return result;
        }
    }

    private sealed class RedeliveryObserver(Guid messageId) : IConsumeObserver
    {
        public TaskCompletionSource<bool> Redelivered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task PreConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;

        public Task PostConsume<T>(ConsumeContext<T> context) where T : class
        {
            if (context.MessageId == messageId)
                Redelivered.TrySetResult(context.ReceiveContext.Redelivered);
            return Task.CompletedTask;
        }

        public Task ConsumeFault<T>(ConsumeContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }

    private sealed class ConcurrentInboxProbe
    {
        public int Arrivals;
        public TaskCompletionSource BothEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource DuplicateObserved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<string> FailureObserved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class CoordinatedInbox(IBookingScreeningEventStore inner, ConcurrentInboxProbe probe) : IBookingScreeningEventStore
    {
        public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync(ScreeningCreatedV1 message, CancellationToken token)
        {
            if (Interlocked.Increment(ref probe.Arrivals) == 2)
                probe.BothEntered.TrySetResult();
            await probe.BothEntered.Task.WaitAsync(token);
            var outcome = await inner.ProcessAsync(message, token);
            if (outcome.IsFailure)
                probe.FailureObserved.TrySetResult(outcome.Error!.Code);
            else if (outcome.Value == ScreeningEventProcessingOutcome.Duplicate)
                probe.DuplicateObserved.TrySetResult();
            return outcome;
        }
    }

    private sealed class CancellableTransport : IOutboxTransport
    {
        public TaskCompletionSource<Guid> Claimed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task PublishAsync(OutboxClaim claim, CancellationToken token)
        {
            Claimed.TrySetResult(claim.MessageId);
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            finally { Cancelled.TrySetResult(); }
        }
    }

    private sealed class BrokerRelay : IAsyncDisposable
    {
        private readonly Socket _listener = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        private readonly CancellationTokenSource _stop = new();
        private readonly Uri _target;
        private readonly List<Task> _connections = [];
        private Task? _accept;
        public Uri Address { get; }

        public BrokerRelay(Uri target)
        {
            _target = target;
            _listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            Address = new UriBuilder(target) { Host = "127.0.0.1", Port = ((IPEndPoint)_listener.LocalEndPoint!).Port }.Uri;
        }

        public void Connect()
        {
            _listener.Listen(16);
            _accept = AcceptAsync(_stop.Token);
        }

        private async Task AcceptAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                var incoming = await _listener.AcceptAsync(token);
                _connections.Add(ForwardAsync(incoming, token));
            }
        }

        private async Task ForwardAsync(Socket incoming, CancellationToken token)
        {
            using (incoming)
            using (var outgoing = new TcpClient())
            using (var closed = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                var port = _target.Port > 0 ? _target.Port : 5672;
                await outgoing.ConnectAsync(_target.Host, port, token);
                await using var client = new NetworkStream(incoming);
                await using var broker = outgoing.GetStream();
                var toBroker = client.CopyToAsync(broker, closed.Token);
                var toClient = broker.CopyToAsync(client, closed.Token);
                await Task.WhenAny(toBroker, toClient);
                await closed.CancelAsync();
                try { await Task.WhenAll(toBroker, toClient); }
                catch (OperationCanceledException) when (closed.IsCancellationRequested) { }
                catch (IOException) { }
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_stop.IsCancellationRequested)
                return;
            await _stop.CancelAsync();
            if (_accept is not null)
            {
                try { await _accept; }
                catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
            }
            _listener.Dispose();
            try { await Task.WhenAll(_connections); }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
            _stop.Dispose();
        }
    }
}
