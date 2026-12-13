using System.Net;
using System.Net.Http.Json;
using Booking.Application;
using CinemaTicket.Infrastructure.Messaging;
using Fulfillment.Domain;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Npgsql;
using Payments.Application;
using Payments.Contracts;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Trait("Category", "Database")]
[Trait("Category", "Messaging")]
public sealed class PaymentBrokerTests
{
    [Theory]
    [InlineData(false, PaymentBookingDisposition.Confirmed)]
    [InlineData(true, PaymentBookingDisposition.Late)]
    public async Task Published_capture_survives_restart_and_duplicate_delivery(
        bool expireBeforeDelivery, PaymentBookingDisposition expectedDisposition)
    {
        var broker = Environment.GetEnvironmentVariable("Messaging__Uri")
            ?? throw new InvalidOperationException("Set Messaging__Uri to the dedicated RabbitMQ test broker.");
        var endpoint = $"cinematicket-payment-tests-{Guid.NewGuid():N}";
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(55));
        var token = deadline.Token;
        await using var database = new CatalogPostgresFixture();
        await database.InitializeAsync();
        await using var setup = new BookingPostgresTestHarness(database);
        await setup.MigrateAsync();

        const string actor = "payment-broker-test";
        var screening = await setup.SeedSnapshotAsync(1);
        using var initialized = await setup.InitializeAsync(screening.ScreeningId, token);
        initialized.EnsureSuccessStatusCode();
        using var reserved = await setup.ReserveAsync(screening.ScreeningId, actor, screening.SeatIds, token);
        var hold = Assert.IsType<ReservationDto>(await reserved.Content.ReadFromJsonAsync<ReservationDto>(token));
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(token);
        Guid paymentId;
        if (!expireBeforeDelivery)
            await InjectCaptureOutboxFailureAsync(connection, token);

        await using (var worker = CreateHost(database, endpoint, broker, worker: true, messaging: false))
        {
            using var client = worker.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/reservations/{hold.Id}")
            {
                Content = JsonContent.Create(new { amountMinor = 1000, currency = "USD" })
            };
            request.Headers.Add("X-Actor-Id", actor);
            using var response = await client.SendAsync(request, token);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            paymentId = Assert.IsType<PaymentDto>(await response.Content.ReadFromJsonAsync<PaymentDto>(token)).Id;
            if (expireBeforeDelivery)
                await WaitForPendingCaptureAsync(connection, paymentId, token);
            else
                await WaitUntilAsync(connection, "SELECT is_called FROM payments.capture_outbox_fault_probe", token);
        }

        if (!expireBeforeDelivery)
        {
            await using var verifyRollback = new NpgsqlCommand("""
                SELECT (SELECT count(*) FROM payments.simulator_operations WHERE decision = 1),
                       (SELECT status FROM payments.intents WHERE id = @id),
                       (SELECT count(*) FROM payments.outbox_messages WHERE event_type = 'Payments.PaymentCaptured')
                """, connection);
            verifyRollback.Parameters.AddWithValue("id", paymentId);
            await using (var rollback = await verifyRollback.ExecuteReaderAsync(token))
            {
                Assert.True(await rollback.ReadAsync(token));
                Assert.Equal(1L, rollback.GetInt64(0));
                Assert.Equal(0, rollback.GetInt32(1));
                Assert.Equal(0L, rollback.GetInt64(2));
            }

            await using var recover = new NpgsqlCommand("""
                DROP TRIGGER fail_capture_outbox ON payments.outbox_messages;
                UPDATE payments.jobs SET lease_until = clock_timestamp() - interval '1 second' WHERE payment_id = @id;
                """, connection);
            recover.Parameters.AddWithValue("id", paymentId);
            await recover.ExecuteNonQueryAsync(token);
            await using var worker = CreateHost(database, endpoint, broker, worker: true, messaging: false);
            using var client = worker.CreateClient();
            await WaitForPendingCaptureAsync(connection, paymentId, token);
        }

        if (expireBeforeDelivery)
            await setup.SetExpiredAsync(hold.Id);
        else
            await InjectFirstReceiptFailureAsync(connection, token);

        var delivery = new CaptureDeliveryObserver(hold.Id);
        await using var publisher = CreateHost(database, endpoint, broker, worker: false, messaging: true, delivery);
        using var publisherClient = publisher.CreateClient();
        await WaitUntilAsync(connection, $"""
            SELECT EXISTS (SELECT 1 FROM payments.jobs
                WHERE payment_id = '{paymentId:D}' AND booking_disposition = {(int)expectedDisposition})
              AND (SELECT count(*) FROM payments.outbox_messages
                WHERE state = 'published' AND payload->>'paymentId' = '{paymentId:D}') = 2
            """, token);
        if (!expireBeforeDelivery)
            await WaitUntilAsync(connection, "SELECT is_called FROM payments.receipt_fault_probe", token);

        await using var requeue = new NpgsqlCommand("""
            UPDATE payments.outbox_messages
            SET state = 'pending', published_at_utc = NULL, next_attempt_at_utc = clock_timestamp()
            WHERE event_type = 'Payments.PaymentCaptured' AND payload->>'paymentId' = @payment
            """, connection);
        requeue.Parameters.AddWithValue("payment", paymentId.ToString("D"));
        Assert.Equal(1, await requeue.ExecuteNonQueryAsync(token));
        await WaitUntilAsync(connection, $"""
            SELECT EXISTS (SELECT 1 FROM payments.outbox_messages
                WHERE state = 'published' AND event_type = 'Payments.PaymentCaptured' AND attempt_count >= 2
                  AND payload->>'paymentId' = '{paymentId:D}')
            """, token);
        await delivery.SecondCompletion.Task.WaitAsync(token);

        await using var verify = new NpgsqlCommand("""
            SELECT (SELECT count(*) FROM payments.booking_confirmation_inbox WHERE payment_id = @payment),
                   (SELECT count(*) FROM payments.outbox_messages WHERE event_type = 'Payments.PaymentBookingResolved'
                       AND payload->>'paymentId' = @payment::uuid::text),
                   (SELECT confirming_payment_id FROM booking.reservations WHERE id = @reservation),
                   (SELECT count(*) FROM payments.simulator_operations WHERE decision = 1),
                   (SELECT count(*) FROM payments.attempts WHERE payment_id = @payment)
            """, connection);
        verify.Parameters.AddWithValue("payment", paymentId);
        verify.Parameters.AddWithValue("reservation", hold.Id);
        await using var reader = await verify.ExecuteReaderAsync(token);
        Assert.True(await reader.ReadAsync(token));
        Assert.Equal(1L, reader.GetInt64(0));
        Assert.Equal(1L, reader.GetInt64(1));
        if (expireBeforeDelivery)
            Assert.True(reader.IsDBNull(2));
        else
            Assert.Equal(paymentId, reader.GetGuid(2));
        Assert.Equal(1L, reader.GetInt64(3));
        Assert.Equal(1L, reader.GetInt64(4));
    }

    private static WebApplicationFactory<Program> CreateHost(CatalogPostgresFixture database, string endpoint, string broker,
        bool worker, bool messaging, CaptureDeliveryObserver? delivery = null,
        bool fulfillment = false, bool simulateRefundTimeout = false) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseSetting("ConnectionStrings:Catalog", database.ConnectionString);
        builder.UseSetting("Messaging:Enabled", messaging.ToString());
        builder.UseSetting("Messaging:Uri", broker);
        builder.UseSetting("Messaging:EndpointName", endpoint);
        builder.UseSetting("Payments:Worker:Enabled", worker.ToString());
        builder.UseSetting("Fulfillment:Worker:Enabled", fulfillment.ToString());
        if (simulateRefundTimeout)
            builder.UseSetting("Payments:Refunds:Mode", "timeout-after-effects");
        builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole());
        if (delivery is not null)
            builder.ConfigureTestServices(services => services.AddConsumeObserver(_ => delivery));
    });

    private static async Task InjectFirstReceiptFailureAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var command = new NpgsqlCommand("""
            CREATE SEQUENCE payments.receipt_fault_probe;
            CREATE FUNCTION payments.fail_first_receipt() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF nextval('payments.receipt_fault_probe') = 1 THEN
                    RAISE EXCEPTION 'injected receipt write failure';
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER fail_first_receipt BEFORE INSERT ON payments.booking_confirmation_inbox
                FOR EACH ROW EXECUTE FUNCTION payments.fail_first_receipt();
            """, connection);
        await command.ExecuteNonQueryAsync(token);
    }

    private static async Task InjectCaptureOutboxFailureAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var command = new NpgsqlCommand("""
            CREATE SEQUENCE payments.capture_outbox_fault_probe;
            CREATE FUNCTION payments.fail_capture_outbox() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM nextval('payments.capture_outbox_fault_probe');
                RAISE EXCEPTION 'injected capture outbox failure';
            END $$;
            CREATE TRIGGER fail_capture_outbox BEFORE INSERT ON payments.outbox_messages
                FOR EACH ROW WHEN (NEW.event_type = 'Payments.PaymentCaptured')
                EXECUTE FUNCTION payments.fail_capture_outbox();
            """, connection);
        await command.ExecuteNonQueryAsync(token);
    }

    private static Task WaitForPendingCaptureAsync(NpgsqlConnection connection, Guid paymentId, CancellationToken token) =>
        WaitUntilAsync(connection, $"""
            SELECT EXISTS (SELECT 1 FROM payments.outbox_messages
                WHERE event_type = 'Payments.PaymentCaptured' AND state = 'pending' AND payload->>'paymentId' = '{paymentId:D}')
            """, token);

    private static async Task WaitUntilAsync(NpgsqlConnection connection, string sql, CancellationToken token)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        while (await command.ExecuteScalarAsync(token) is not true)
            await Task.Delay(TimeSpan.FromMilliseconds(100), token);
    }

    private sealed class CaptureDeliveryObserver(Guid reservationId) : IConsumeObserver
    {
        private int _completed;
        public TaskCompletionSource SecondCompletion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PreConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;

        public Task PostConsume<T>(ConsumeContext<T> context) where T : class
        {
            if (context.ReceiveContext.InputAddress.AbsolutePath.EndsWith("-apply-payment-v1", StringComparison.Ordinal) &&
                context.Message is IntegrationEnvelope envelope && envelope.EventType == PaymentCapturedV1.LogicalEventType &&
                envelope.CorrelationId == reservationId && Interlocked.Increment(ref _completed) == 2)
                SecondCompletion.TrySetResult();
            return Task.CompletedTask;
        }

        public Task ConsumeFault<T>(ConsumeContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }
}
