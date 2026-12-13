using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;
using Booking.Application;

namespace CinemaTicket.IntegrationTests;

[Trait("Category", "Database")]
[Trait("Category", "Messaging")]
public sealed class FulfillmentBrokerTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Fulfillment_issues_tickets_or_recovers_late_refund_after_restart(bool lateCapture, bool failSagaCompletion)
    {
        var broker = Environment.GetEnvironmentVariable("Messaging__Uri")
            ?? throw new InvalidOperationException("Set Messaging__Uri to the dedicated RabbitMQ test broker.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        var token = timeout.Token;
        await using var database = new CatalogPostgresFixture();
        await database.InitializeAsync();
        await using var setup = new BookingPostgresTestHarness(database);
        await setup.MigrateAsync();
        var endpoint = $"cinematicket-fulfillment-{Guid.NewGuid():N}";
        const string actor = "fulfillment-broker";

        var (screening, seats) = await setup.SeedSnapshotAsync(2);
        (await setup.InitializeAsync(screening)).EnsureSuccessStatusCode();
        using var reservationResponse = await setup.ReserveAsync(screening, actor, seats);
        var reservation = Assert.IsType<ReservationDto>(await reservationResponse.Content.ReadFromJsonAsync<ReservationDto>(token));
        Assert.True(await ReservationIsPayableAsync(database.ConnectionString, reservation.Id, actor, token));
        Guid paymentId;
        await using (var paymentHost = CreateHost(database.ConnectionString, endpoint, broker, worker: true, messaging: false, saga: false, timeoutRefund: false))
        {
            using var client = paymentHost.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/reservations/{reservation.Id}")
            {
                Content = JsonContent.Create(new { amountMinor = 1000, currency = "USD" })
            };
            request.Headers.Add("X-Actor-Id", actor);
            using var response = await client.SendAsync(request, token);
            if (response.StatusCode != HttpStatusCode.Accepted)
                throw new InvalidOperationException($"Payment admission failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(token)}");
            paymentId = (await response.Content.ReadFromJsonAsync<Payments.Application.PaymentDto>(token))!.Id;
            await UntilAsync(database.ConnectionString, """
                SELECT EXISTS (SELECT 1 FROM payments.outbox_messages
                    WHERE event_type = 'Payments.PaymentCaptured' AND state = 'pending'
                      AND payload->>'paymentId' = @id::uuid::text)
                """, paymentId, token);
            await UntilAsync(database.ConnectionString,
                "SELECT status = 2 FROM payments.intents WHERE id = @id", paymentId, token);
        }

        if (lateCapture)
            await setup.SetExpiredAsync(reservation.Id);

        long initialFence = 0;
        Guid operationId;
        if (failSagaCompletion)
            await AddTerminalFailureTriggerAsync(database.ConnectionString, token);

        await using (var sagaHost = CreateHost(database.ConnectionString, endpoint, broker, worker: false, messaging: true, saga: true, timeoutRefund: lateCapture))
        {
            using var sagaClient = sagaHost.CreateClient();
            await UntilAsync(database.ConnectionString, failSagaCompletion
                ? "SELECT EXISTS (SELECT 1 FROM fulfillment.processes WHERE reservation_id = @id AND state = 2) AND EXISTS (SELECT 1 FROM ticketing.ticket_issuances i WHERE i.reservation_id = @id AND (SELECT count(*) FROM ticketing.tickets t WHERE t.operation_id = i.operation_id) = 2) AND EXISTS (SELECT 1 FROM fulfillment.jobs WHERE reservation_id = @id AND lease_owner IS NOT NULL)"
                : lateCapture
                    ? "SELECT state = 5 FROM fulfillment.processes WHERE reservation_id = @id"
                    : "SELECT state = 4 FROM fulfillment.processes WHERE reservation_id = @id", reservation.Id, token);

            operationId = await ReadGuidAsync(database.ConnectionString,
                "SELECT operation_id FROM fulfillment.processes WHERE reservation_id = @id", reservation.Id, token);
            if (failSagaCompletion)
                initialFence = await ReadLongAsync(database.ConnectionString,
                    "SELECT fence FROM fulfillment.jobs WHERE reservation_id = @id", reservation.Id, token);
            else
                await AssertEffectsAsync(database.ConnectionString, reservation.Id, paymentId, seats, lateCapture, operationId, token);
        }

        if (failSagaCompletion)
        {
            await DropTerminalFailureTriggerAsync(database.ConnectionString, token);
            await ExecuteAsync(database.ConnectionString,
                "UPDATE fulfillment.jobs SET lease_until = clock_timestamp() - interval '1 second' WHERE reservation_id = @id",
                reservation.Id, token);

            await using var recoveredHost = CreateHost(database.ConnectionString, endpoint, broker,
                worker: false, messaging: true, saga: true, timeoutRefund: false);
            using var recoveredClient = recoveredHost.CreateClient();
            await UntilAsync(database.ConnectionString,
                "SELECT state = 4 FROM fulfillment.processes WHERE reservation_id = @id", reservation.Id, token);
            Assert.Equal(initialFence + 1, await ReadLongAsync(database.ConnectionString,
                "SELECT fence FROM fulfillment.jobs WHERE reservation_id = @id", reservation.Id, token));
            Assert.Equal(operationId, await ReadGuidAsync(database.ConnectionString,
                "SELECT operation_id FROM fulfillment.processes WHERE reservation_id = @id", reservation.Id, token));
            await AssertEffectsAsync(database.ConnectionString, reservation.Id, paymentId, seats,
                lateCapture: false, operationId, token);
        }
    }

    private static WebApplicationFactory<Program> CreateHost(string connection, string endpoint, string broker,
        bool worker, bool messaging, bool saga, bool timeoutRefund) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseSetting("ConnectionStrings:Catalog", connection);
        builder.UseSetting("ConnectionStrings:Scheduling", connection);
        builder.UseSetting("ConnectionStrings:Booking", connection);
        builder.UseSetting("ConnectionStrings:Payments", connection);
        builder.UseSetting("ConnectionStrings:Ticketing", connection);
        builder.UseSetting("ConnectionStrings:Fulfillment", connection);
        builder.UseSetting("Messaging:Enabled", messaging.ToString());
        builder.UseSetting("Messaging:Uri", broker);
        builder.UseSetting("Messaging:EndpointName", endpoint);
        builder.UseSetting("Payments:Worker:Enabled", worker.ToString());
        builder.UseSetting("Fulfillment:Worker:Enabled", saga.ToString());
        builder.UseSetting("Payments:Refunds:Mode", timeoutRefund ? "timeout-after-effects" : "capture");
        builder.UseSetting("Booking:Expiration:Enabled", "false");
        builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole());
    });

    private static async Task<bool> ReservationIsPayableAsync(string connectionString, Guid id, string actor, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand("""
            SELECT status = 0 AND actor_id = @actor AND expires_at_utc > clock_timestamp()
            FROM booking.reservations WHERE id = @id
            """, connection);
        command.Parameters.AddWithValue("actor", actor);
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteScalarAsync(token) is true;
    }

    private static async Task UntilAsync(string connectionString, string sql, Guid id, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        while (await command.ExecuteScalarAsync(token) is not true)
            await Task.Delay(100, token);
    }

    private static async Task<long> CountAsync(NpgsqlConnection connection, string sql, Guid id)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task<Guid> ReadGuidAsync(string connectionString, string sql, Guid id, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (Guid)(await command.ExecuteScalarAsync(token))!;
    }

    private static async Task<long> ReadLongAsync(string connectionString, string sql, Guid id, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Convert.ToInt64(await command.ExecuteScalarAsync(token));
    }

    private static async Task<Guid[]> ReadTicketSeatsAsync(string connectionString, Guid reservationId, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(
            "SELECT array_agg(t.seat_id ORDER BY t.seat_id) FROM ticketing.tickets t JOIN ticketing.ticket_issuances i USING (operation_id) WHERE i.reservation_id = @id", connection);
        command.Parameters.AddWithValue("id", reservationId);
        return (Guid[])(await command.ExecuteScalarAsync(token))!;
    }

    private static async Task AssertEffectsAsync(string connectionString, Guid reservationId, Guid paymentId,
        Guid[] reservedSeats, bool lateCapture, Guid operationId, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        if (lateCapture)
        {
            Assert.Equal(1L, await CountAsync(connection,
                "SELECT count(*) FROM payments.simulator_refund_operations", paymentId));
            Assert.Equal(1L, await CountAsync(connection, "SELECT count(*) FROM payments.refunds", paymentId));
            Assert.Equal(operationId, await ReadGuidAsync(connectionString,
                "SELECT operation_id FROM payments.refunds WHERE payment_id = @id", paymentId, token));
        }
        else
        {
            Assert.Equal(2L, await CountAsync(connection,
                "SELECT count(*) FROM ticketing.tickets t JOIN ticketing.ticket_issuances i USING (operation_id) WHERE i.reservation_id = @id", reservationId));
            Assert.Equal(1L, await CountAsync(connection, "SELECT count(*) FROM ticketing.ticket_issuances", reservationId));
            Assert.Equal(reservedSeats.Order(), (await ReadTicketSeatsAsync(connectionString, reservationId, token)).Order());
            Assert.Equal(operationId, await ReadGuidAsync(connectionString,
                "SELECT operation_id FROM ticketing.ticket_issuances WHERE reservation_id = @id", reservationId, token));
        }

        Assert.Equal(operationId, await ReadGuidAsync(connectionString,
            "SELECT operation_id FROM fulfillment.processes WHERE reservation_id = @id", reservationId, token));
    }

    private static async Task AddTerminalFailureTriggerAsync(string connectionString, CancellationToken token) =>
        await ExecuteDdlAsync(connectionString, """
            CREATE FUNCTION fulfillment.qa_fail_terminal_completion() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.state IN (4, 5) THEN RAISE EXCEPTION 'injected failure after downstream commit'; END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER qa_fail_terminal_completion BEFORE UPDATE OF state ON fulfillment.processes
            FOR EACH ROW EXECUTE FUNCTION fulfillment.qa_fail_terminal_completion();
            """, token);

    private static async Task DropTerminalFailureTriggerAsync(string connectionString, CancellationToken token) =>
        await ExecuteDdlAsync(connectionString, """
            DROP TRIGGER qa_fail_terminal_completion ON fulfillment.processes;
            DROP FUNCTION fulfillment.qa_fail_terminal_completion();
            """, token);

    private static async Task ExecuteAsync(string connectionString, string sql, Guid id, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(token);
    }

    private static async Task ExecuteDdlAsync(string connectionString, string sql, CancellationToken token)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(token);
    }
}
