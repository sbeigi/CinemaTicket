using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Payments.Contracts;
using Payments.Domain;
using Payments.Infrastructure;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class PaymentRefundPostgresTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Timeout_after_effect_is_reconciled_from_durable_provider_receipt_and_full_refund_is_unique()
    {
        await using var database = new CatalogPostgresFixture(fixture.ConnectionString);
        await database.InitializeAsync();
        await using var harness = new BookingPostgresTestHarness(database);
        await harness.MigrateAsync();

        var (screeningId, seats) = await harness.SeedSnapshotAsync(1);
        (await harness.InitializeAsync(screeningId)).EnsureSuccessStatusCode();
        using var reservationResponse = await harness.ReserveAsync(screeningId, "refund-late-capture", seats);
        reservationResponse.EnsureSuccessStatusCode();
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<RefundReservationDto>();
        Assert.NotNull(reservation);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"/api/v1/payments/reservations/{reservation.Id}")
        {
            Content = JsonContent.Create(new { amountMinor = 1000, currency = "USD" })
        };
        request.Headers.Add("X-Actor-Id", "refund-late-capture");
        using var admission = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, admission.StatusCode);
        var payment = await admission.Content.ReadFromJsonAsync<RefundPaymentDto>();
        Assert.NotNull(payment);

        using var worker = CreateWorkerHost(database.ConnectionString);
        using var client = worker.CreateClient();
        await WaitUntilAsync(async () => await ReadIntAsync(database.ConnectionString,
            "SELECT status FROM payments.intents WHERE id = @id", payment.Id) == (int)PaymentStatus.Captured,
            TimeSpan.FromSeconds(20));
        await ExecuteAsync(database.ConnectionString,
            "UPDATE payments.jobs SET booking_disposition = 2 WHERE payment_id = @id", payment.Id);

        var operationId = Guid.NewGuid();
        await using var scope = worker.Services.CreateAsyncScope();
        var refunds = scope.ServiceProvider.GetRequiredService<IPaymentRefunds>();
        Assert.Equal(PaymentRefundOutcome.Retry,
            await refunds.RefundAsync(operationId, payment.Id, reservation.Id, default));
        Assert.Equal(1L, await CountAsync(database.ConnectionString,
            "SELECT count(*) FROM payments.simulator_refund_operations WHERE refund_id = (SELECT refund_id FROM payments.refunds WHERE payment_id = @id)",
            payment.Id));
        Assert.Equal(0, await ReadIntAsync(database.ConnectionString,
            "SELECT status FROM payments.refunds WHERE payment_id = @id", payment.Id));

        // A new scope models a saga retry after process restart; the simulator receipt is reused.
        await using var retryScope = worker.Services.CreateAsyncScope();
        var retry = retryScope.ServiceProvider.GetRequiredService<IPaymentRefunds>();
        Assert.Equal(PaymentRefundOutcome.Refunded,
            await retry.RefundAsync(operationId, payment.Id, reservation.Id, default));
        Assert.Equal(PaymentRefundOutcome.Refunded,
            await retry.RefundAsync(operationId, payment.Id, reservation.Id, default));
        Assert.Equal(PaymentRefundOutcome.Rejected,
            await retry.RefundAsync(Guid.NewGuid(), payment.Id, reservation.Id, default));
        Assert.Equal(PaymentRefundOutcome.Rejected,
            await retry.RefundAsync(operationId, payment.Id, Guid.NewGuid(), default));

        Assert.Equal(1L, await CountAsync(database.ConnectionString,
            "SELECT count(*) FROM payments.refunds WHERE payment_id = @id AND status = 1", payment.Id));
        Assert.Equal(1L, await CountAsync(database.ConnectionString,
            "SELECT count(*) FROM payments.simulator_refund_operations", payment.Id));
    }

    [Fact]
    public async Task Confirmed_booking_disposition_rejects_refund_without_creating_intent()
    {
        await using var database = new CatalogPostgresFixture(fixture.ConnectionString);
        await database.InitializeAsync();
        await using var harness = new BookingPostgresTestHarness(database);
        await harness.MigrateAsync();
        var (screeningId, seats) = await harness.SeedSnapshotAsync(1);
        (await harness.InitializeAsync(screeningId)).EnsureSuccessStatusCode();
        using var reservationResponse = await harness.ReserveAsync(screeningId, "refund-confirmed", seats);
        reservationResponse.EnsureSuccessStatusCode();
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<RefundReservationDto>();
        Assert.NotNull(reservation);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"/api/v1/payments/reservations/{reservation.Id}")
        {
            Content = JsonContent.Create(new { amountMinor = 1000, currency = "USD" })
        };
        request.Headers.Add("X-Actor-Id", "refund-confirmed");
        using var admission = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, admission.StatusCode);
        var payment = await admission.Content.ReadFromJsonAsync<RefundPaymentDto>();
        Assert.NotNull(payment);

        using var worker = CreateWorkerHost(database.ConnectionString);
        using var client = worker.CreateClient();
        await WaitUntilAsync(async () => await ReadIntAsync(database.ConnectionString,
            "SELECT status FROM payments.intents WHERE id = @id", payment.Id) == (int)PaymentStatus.Captured,
            TimeSpan.FromSeconds(20));
        await ExecuteAsync(database.ConnectionString,
            "UPDATE payments.jobs SET booking_disposition = 1 WHERE payment_id = @id", payment.Id);
        await using var scope = worker.Services.CreateAsyncScope();
        var refunds = scope.ServiceProvider.GetRequiredService<IPaymentRefunds>();
        Assert.Equal(PaymentRefundOutcome.Rejected,
            await refunds.RefundAsync(Guid.NewGuid(), payment.Id, reservation.Id, default));
        Assert.Equal(0L, await CountAsync(database.ConnectionString,
            "SELECT count(*) FROM payments.refunds WHERE payment_id = @id", payment.Id));
    }

    private static WebApplicationFactory<Program> CreateWorkerHost(string connectionString) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Catalog", connectionString);
            builder.UseSetting("ConnectionStrings:Payments", connectionString);
            builder.UseSetting("Payments:Worker:Enabled", "true");
            builder.UseSetting("Payments:Worker:PollInterval", "00:00:01");
            builder.UseSetting("Payments:Worker:LeaseDuration", "00:00:05");
            builder.UseSetting("Payments:Worker:GatewayTimeout", "00:00:01");
            builder.UseSetting("Payments:Refunds:Mode", "timeout-after-effects");
        });

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        using var deadline = new CancellationTokenSource(timeout);
        while (!deadline.IsCancellationRequested)
        {
            if (await condition()) return;
            try { await Task.Delay(50, deadline.Token); }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested) { break; }
        }
        Assert.Fail("The payment worker did not capture the payment in time.");
    }

    private static async Task ExecuteAsync(string connectionString, string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<int> ReadIntAsync(string connectionString, string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (int)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<long> CountAsync(string connectionString, string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private sealed record RefundReservationDto(Guid Id);
    private sealed record RefundPaymentDto(Guid Id);
}
