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
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fulfillment_issues_tickets_or_recovers_late_refund_after_restart(bool lateCapture)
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

        await using (var sagaHost = CreateHost(database.ConnectionString, endpoint, broker, worker: false, messaging: true, saga: true, timeoutRefund: lateCapture))
        {
            using var sagaClient = sagaHost.CreateClient();
            await UntilAsync(database.ConnectionString, lateCapture
                ? "SELECT state = 5 FROM fulfillment.processes WHERE reservation_id = @id"
                : "SELECT state = 4 FROM fulfillment.processes WHERE reservation_id = @id", reservation.Id, token);

            await using var connection = new NpgsqlConnection(database.ConnectionString);
            await connection.OpenAsync(token);
            if (lateCapture)
            {
                Assert.Equal(1L, await CountAsync(connection,
                    "SELECT count(*) FROM payments.simulator_refund_operations", paymentId));
                Assert.Equal(1L, await CountAsync(connection, "SELECT count(*) FROM payments.refunds", paymentId));
                var refundOperation = await ReadGuidAsync(connection,
                    "SELECT operation_id FROM payments.refunds WHERE payment_id = @id", paymentId);
                Assert.NotEqual(Guid.Empty, refundOperation);
                Assert.Equal(refundOperation, await ReadGuidAsync(connection,
                    "SELECT operation_id FROM fulfillment.processes WHERE reservation_id = @id", reservation.Id));
                Assert.Equal(1L, await CountAsync(connection, "SELECT count(*) FROM payments.simulator_refund_operations", paymentId));
            }
            else
            {
                Assert.Equal(2L, await CountAsync(connection, "SELECT count(*) FROM ticketing.tickets", reservation.Id));
                Assert.Equal(1L, await CountAsync(connection, "SELECT count(*) FROM ticketing.ticket_issuances", reservation.Id));
                var ticketOperation = await ReadGuidAsync(connection,
                    "SELECT operation_id FROM ticketing.ticket_issuances WHERE reservation_id = @id", reservation.Id);
                Assert.NotEqual(Guid.Empty, ticketOperation);
                Assert.Equal(ticketOperation, await ReadGuidAsync(connection,
                    "SELECT operation_id FROM fulfillment.processes WHERE reservation_id = @id", reservation.Id));
            }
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

    private static async Task<Guid> ReadGuidAsync(NpgsqlConnection connection, string sql, Guid id)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }
}
