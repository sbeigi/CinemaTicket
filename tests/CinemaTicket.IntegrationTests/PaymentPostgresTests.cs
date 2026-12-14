using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Booking.Application;
using Booking.Contracts;
using Booking.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Payments.Application;
using Payments.Domain;
using Payments.Infrastructure;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class PaymentPostgresTests(CatalogPostgresFixture fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Admission_requires_actor_owned_open_booking_and_fixed_demo_price()
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        await using var harness = await CreateHarnessAsync(database);
        var (screeningId, seats) = await harness.SeedSnapshotAsync(2);
        (await harness.InitializeAsync(screeningId)).EnsureSuccessStatusCode();
        using var reservationResponse = await harness.ReserveAsync(screeningId, "payment-owner", seats);
        reservationResponse.EnsureSuccessStatusCode();
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions);
        Assert.NotNull(reservation);

        using var wrongOwner = await InitiateAsync(harness.Client, reservation.Id, "another-actor", 1000, "USD");
        Assert.Equal(HttpStatusCode.NotFound, wrongOwner.StatusCode);

        using var wrongAmount = await InitiateAsync(harness.Client, reservation.Id, "payment-owner", 1001, "USD");
        Assert.Equal(HttpStatusCode.BadRequest, wrongAmount.StatusCode);
        Assert.True(await HasValidationCodeAsync(wrongAmount, "Payments.Amount.Invalid"));

        using var wrongCurrency = await InitiateAsync(harness.Client, reservation.Id, "payment-owner", 1000, "EUR");
        Assert.Equal(HttpStatusCode.BadRequest, wrongCurrency.StatusCode);
        Assert.True(await HasValidationCodeAsync(wrongCurrency, "Payments.Currency.Invalid"));

        using var accepted = await InitiateAsync(harness.Client, reservation.Id, "payment-owner", 1000, "USD");
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var payment = await accepted.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        Assert.NotNull(payment);
        Assert.Equal(reservation.Id, payment.ReservationId);
        Assert.Equal(1000, payment.AmountMinor);
        Assert.Equal("USD", payment.Currency);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.Equal(1L, await CountForReservationAsync(database.ConnectionString, "payments.intents", reservation.Id));
    }

    [Fact]
    public async Task Concurrent_initiations_for_one_reservation_return_one_stable_payment()
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        await using var harness = await CreateHarnessAsync(database);
        var (screeningId, seats) = await harness.SeedSnapshotAsync(1);
        (await harness.InitializeAsync(screeningId)).EnsureSuccessStatusCode();
        using var reservationResponse = await harness.ReserveAsync(screeningId, "payment-replay", seats);
        reservationResponse.EnsureSuccessStatusCode();
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions);
        Assert.NotNull(reservation);

        var responses = await Task.WhenAll(Enumerable.Range(0, 12)
            .Select(_ => InitiateAsync(harness.Client, reservation.Id, "payment-replay", 1000, "USD")));
        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.Accepted, response.StatusCode));
            var payments = await Task.WhenAll(responses.Select(response => response.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions)));
            Assert.All(payments, Assert.NotNull);
            Assert.Single(payments.Select(payment => payment!.Id).Distinct());
            Assert.All(payments, payment => Assert.Equal(reservation.Id, payment!.ReservationId));
            Assert.Equal(1L, await CountForReservationAsync(database.ConnectionString, "payments.intents", reservation.Id));
            Assert.Equal(1L, await CountForReservationAsync(database.ConnectionString, "payments.jobs", reservation.Id));
        }
        finally
        {
            foreach (var response in responses)
                response.Dispose();
        }
    }

    [Fact]
    public async Task Failed_job_insert_rolls_back_the_payment_intent()
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        await using var harness = await CreateHarnessAsync(database);
        var (screeningId, seats) = await harness.SeedSnapshotAsync(1);
        (await harness.InitializeAsync(screeningId)).EnsureSuccessStatusCode();
        using var reservationResponse = await harness.ReserveAsync(screeningId, "payment-atomicity", seats);
        reservationResponse.EnsureSuccessStatusCode();
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions);
        Assert.NotNull(reservation);
        await using var scope = harness.Services.CreateAsyncScope();
        var window = await scope.ServiceProvider.GetRequiredService<IReservationPaymentWindowReader>()
            .FindOpenAsync(reservation.Id, "payment-atomicity", default);
        Assert.NotNull(window);
        var intent = PaymentIntent.Start(new PaymentId(Guid.NewGuid()), reservation.Id, "payment-atomicity",
            1000, "USD", window.ExpiresAtUtc);
        await ExecuteAsync(database.ConnectionString, """
            CREATE FUNCTION payments.fail_test_payment_job() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'injected payment job failure';
            END
            $$;
            CREATE TRIGGER fail_test_payment_job BEFORE INSERT ON payments.jobs
            FOR EACH ROW EXECUTE FUNCTION payments.fail_test_payment_job();
            """);
        try
        {
            var failure = await Assert.ThrowsAsync<DbUpdateException>(() =>
                scope.ServiceProvider.GetRequiredService<IPaymentIntents>().AdmitAsync(intent, default));
            Assert.Equal(PostgresErrorCodes.RaiseException, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
            Assert.Equal(0L, await CountForReservationAsync(database.ConnectionString, "payments.intents", reservation.Id));
            Assert.Equal(0L, await CountForReservationAsync(database.ConnectionString, "payments.jobs", reservation.Id));
        }
        finally
        {
            await ExecuteAsync(database.ConnectionString, """
                DROP TRIGGER fail_test_payment_job ON payments.jobs;
                DROP FUNCTION payments.fail_test_payment_job();
                """);
        }

        var retry = await scope.ServiceProvider.GetRequiredService<IPaymentIntents>().AdmitAsync(intent, default);
        Assert.NotNull(retry);
        Assert.Equal(intent.Id.Value, retry.Id);
        Assert.Equal(1L, await CountForReservationAsync(database.ConnectionString, "payments.intents", reservation.Id));
        Assert.Equal(1L, await CountForReservationAsync(database.ConnectionString, "payments.jobs", reservation.Id));
    }

    [Fact]
    public async Task Worker_reconciles_unknown_charge_after_stale_lease_with_the_same_gateway_operation()
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        await using var harness = await CreateHarnessAsync(database);
        var (screeningId, seats) = await harness.SeedSnapshotAsync(1);
        (await harness.InitializeAsync(screeningId)).EnsureSuccessStatusCode();
        using var reservationResponse = await harness.ReserveAsync(screeningId, "payment-recovery", seats);
        reservationResponse.EnsureSuccessStatusCode();
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions);
        Assert.NotNull(reservation);
        using var admission = await InitiateAsync(harness.Client, reservation.Id, "payment-recovery", 1000, "USD");
        Assert.Equal(HttpStatusCode.Accepted, admission.StatusCode);
        var payment = await admission.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        Assert.NotNull(payment);

        Guid operationId;
        Guid attemptId;
        using (var firstWorker = CreateWorkerHost(database.ConnectionString, "timeout-after-effects",
                   pollInterval: TimeSpan.FromMinutes(1)))
        {
            using var client = firstWorker.CreateClient();
            await WaitUntilAsync(async () => await ReadPaymentFailureCountAsync(database.ConnectionString, payment.Id) >= 1,
                TimeSpan.FromSeconds(20), "The first worker did not persist its unknown gateway result.");
            operationId = await ReadOperationIdAsync(database.ConnectionString, payment.Id);
            attemptId = await ReadAttemptIdAsync(database.ConnectionString, payment.Id);
            Assert.Equal(1L, await CountForOperationAsync(database.ConnectionString, operationId));

            // Keep this Unknown payment from being reconciled while the independent payment used
            // for webhook conflict coverage is prepared and processed below.
            await using (var delayConnection = new NpgsqlConnection(database.ConnectionString))
            {
                await delayConnection.OpenAsync();
                await using var delay = new NpgsqlCommand("UPDATE payments.jobs SET next_run_at = clock_timestamp() + interval '5 minutes' WHERE payment_id = @payment_id", delayConnection);
                delay.Parameters.AddWithValue("payment_id", payment.Id);
                Assert.Equal(1, await delay.ExecuteNonQueryAsync());
            }

            var (otherScreeningId, otherSeats) = await harness.SeedSnapshotAsync(1);
            (await harness.InitializeAsync(otherScreeningId)).EnsureSuccessStatusCode();
            using var otherReservationResponse = await harness.ReserveAsync(otherScreeningId, "payment-webhook-other", otherSeats);
            otherReservationResponse.EnsureSuccessStatusCode();
            var otherReservation = await otherReservationResponse.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions);
            Assert.NotNull(otherReservation);
            using var otherAdmission = await InitiateAsync(harness.Client, otherReservation.Id, "payment-webhook-other", 1000, "USD");
            Assert.Equal(HttpStatusCode.Accepted, otherAdmission.StatusCode);
            var otherPayment = await otherAdmission.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
            Assert.NotNull(otherPayment);
            Guid otherOperationId;
            Guid otherAttemptId;
            using (var otherWorker = CreateWorkerHost(database.ConnectionString, "capture"))
            {
                using var otherClient = otherWorker.CreateClient();
                await WaitUntilAsync(async () => await ReadPaymentStatusAsync(database.ConnectionString, otherPayment.Id) == (int)PaymentStatus.Captured,
                    TimeSpan.FromSeconds(20), "The independent worker did not capture the second payment for webhook conflict coverage.");
                otherOperationId = await ReadOperationIdAsync(database.ConnectionString, otherPayment.Id);
                otherAttemptId = await ReadAttemptIdAsync(database.ConnectionString, otherPayment.Id);
            }

            await using var webhookScope = firstWorker.Services.CreateAsyncScope();
            var webhook = webhookScope.ServiceProvider.GetRequiredService<IPaymentGatewayWebhookInbox>();
            var notificationId = Guid.NewGuid();
            Assert.Equal(GatewayWebhookAcceptance.Accepted,
                await webhook.AcceptAsync(0, notificationId, operationId, attemptId, default));
            Assert.Equal(GatewayWebhookAcceptance.Duplicate,
                await webhook.AcceptAsync(0, notificationId, operationId, attemptId, default));
            Assert.Equal(GatewayWebhookAcceptance.Conflict,
                await webhook.AcceptAsync(0, notificationId, otherOperationId, otherAttemptId, default));
            Assert.Equal(GatewayWebhookAcceptance.Rejected,
                await webhook.AcceptAsync(0, Guid.NewGuid(), operationId, otherAttemptId, default));
        }

        await using (var connection = new NpgsqlConnection(database.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                UPDATE payments.jobs
                SET lease_owner = @stale_owner, lease_until = clock_timestamp() - interval '1 second',
                    next_run_at = clock_timestamp()
                WHERE payment_id = @payment_id
                """, connection);
            command.Parameters.AddWithValue("stale_owner", Guid.NewGuid());
            command.Parameters.AddWithValue("payment_id", payment.Id);
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }

        using (var restartedWorker = CreateWorkerHost(database.ConnectionString, "capture"))
        {
            using var client = restartedWorker.CreateClient();
            await WaitUntilAsync(async () => await ReadPaymentStatusAsync(database.ConnectionString, payment.Id) == (int)PaymentStatus.Captured,
                TimeSpan.FromSeconds(20), "The restarted worker did not reconcile the unknown charge.");
            await using var webhookScope = restartedWorker.Services.CreateAsyncScope();
            var webhook = webhookScope.ServiceProvider.GetRequiredService<IPaymentGatewayWebhookInbox>();
            Assert.Equal(GatewayWebhookAcceptance.Ignored,
                await webhook.AcceptAsync(0, Guid.NewGuid(), operationId, attemptId, default));

            using var replay = await InitiateAsync(harness.Client, reservation.Id, "payment-recovery", 1000, "USD");
            Assert.Equal(HttpStatusCode.Accepted, replay.StatusCode);
            var replayedPayment = await replay.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
            Assert.NotNull(replayedPayment);
            Assert.Equal(payment.Id, replayedPayment.Id);
            Assert.Equal(PaymentStatus.Pending, replayedPayment.Status);
        }

        using var current = await GetPaymentAsync(harness.Client, payment.Id, "payment-recovery");
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        var currentPayment = await current.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        Assert.NotNull(currentPayment);
        Assert.Equal(PaymentStatus.Captured, currentPayment.Status);
        Assert.Equal(operationId, await ReadOperationIdAsync(database.ConnectionString, payment.Id));
        Assert.Equal(1L, await CountForOperationAsync(database.ConnectionString, operationId));
        Assert.True(await ReadJobFenceAsync(database.ConnectionString, payment.Id) >= 2);
    }

    [Theory]
    [InlineData("permanently-unavailable", "permanently-unavailable", "capture", 2, (int)PaymentStatus.Captured, 3)]
    [InlineData("decline", "capture", "capture", 0, (int)PaymentStatus.Declined, 1)]
    public async Task Worker_fails_over_only_after_permanent_operation_level_unavailability(string gateway0,
        string gateway1, string gateway2, int expectedGateway, int expectedStatus, int expectedAttempts)
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        await using var harness = await CreateHarnessAsync(database);
        var payment = await CreatePaymentAsync(harness, "payment-routing");
        using var worker = CreateWorkerHost(database.ConnectionString, gateway0, gateway1, gateway2);
        using var client = worker.CreateClient();
        await WaitUntilAsync(async () => await ReadPaymentStatusAsync(database.ConnectionString, payment.Id) == expectedStatus,
            TimeSpan.FromSeconds(20), "The payment worker did not reach the expected terminal gateway decision.");

        Assert.Equal(expectedGateway, await ReadGatewayIndexAsync(database.ConnectionString, payment.Id));
        Assert.Equal((long)expectedAttempts, await CountAttemptsAsync(database.ConnectionString, payment.Id));
        Assert.Equal(expectedStatus, await ReadPaymentStatusAsync(database.ConnectionString, payment.Id));
    }

    [Fact]
    public async Task Timeout_before_effects_retries_same_operation_until_expiry_then_seals_without_capture()
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        await using var harness = await CreateHarnessAsync(database);
        var payment = await CreatePaymentAsync(harness, "payment-timeout-deadline");
        using var worker = CreateWorkerHost(database.ConnectionString, "timeout-before-effects");
        using var client = worker.CreateClient();
        await WaitUntilAsync(async () => await ReadPaymentFailureCountAsync(database.ConnectionString, payment.Id) >= 1,
            TimeSpan.FromSeconds(20), "The unknown payment result was not retried before its deadline.");
        var operationId = await ReadOperationIdAsync(database.ConnectionString, payment.Id);
        Assert.Equal((int)PaymentStatus.Unknown, await ReadPaymentStatusAsync(database.ConnectionString, payment.Id));
        Assert.Equal(0L, await CountForOperationAsync(database.ConnectionString, operationId));

        await using (var connection = new NpgsqlConnection(database.ConnectionString))
        {
            await connection.OpenAsync();
            await using (var expire = new NpgsqlCommand("UPDATE payments.intents SET expires_at_utc = clock_timestamp() - interval '1 second' WHERE id = @id", connection))
            {
                expire.Parameters.AddWithValue("id", payment.Id);
                Assert.Equal(1, await expire.ExecuteNonQueryAsync());
            }
            await using (var wake = new NpgsqlCommand("UPDATE payments.jobs SET next_run_at = clock_timestamp() WHERE payment_id = @id", connection))
            {
                wake.Parameters.AddWithValue("id", payment.Id);
                Assert.Equal(1, await wake.ExecuteNonQueryAsync());
            }
        }

        await WaitUntilAsync(async () => await ReadPaymentStatusAsync(database.ConnectionString, payment.Id) == (int)PaymentStatus.Unavailable,
            TimeSpan.FromSeconds(20), "An expired unknown operation did not seal as unavailable.");
        Assert.Equal(0, await ReadGatewayIndexAsync(database.ConnectionString, payment.Id));
        Assert.Equal(1L, await CountAttemptsAsync(database.ConnectionString, payment.Id));
        Assert.Equal(1L, await CountForOperationAsync(database.ConnectionString, operationId));
        Assert.Equal((int)GatewayDecision.PermanentlyUnavailable, await ReadSimulatorDecisionAsync(database.ConnectionString, operationId));
    }

    [Fact]
    public async Task Booking_confirms_once_for_same_payment_replays_conflict_and_honors_deadline()
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        await using var harness = await CreateHarnessAsync(database);
        var (screeningId, seats) = await harness.SeedSnapshotAsync(2);
        (await harness.InitializeAsync(screeningId)).EnsureSuccessStatusCode();
        using var reservationResponse = await harness.ReserveAsync(screeningId, "payment-booking", [seats[0]]);
        reservationResponse.EnsureSuccessStatusCode();
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions);
        Assert.NotNull(reservation);

        await using var scope = harness.Services.CreateAsyncScope();
        var confirmation = scope.ServiceProvider.GetRequiredService<IReservationConfirmation>();
        var paymentId = Guid.NewGuid();
        Assert.Equal(ReservationConfirmationOutcome.Confirmed,
            (await confirmation.ConfirmAsync(reservation.Id, paymentId, default)).Outcome);
        Assert.Equal(ReservationConfirmationOutcome.Confirmed,
            (await confirmation.ConfirmAsync(reservation.Id, paymentId, default)).Outcome);
        Assert.Equal(ReservationConfirmationOutcome.ConflictingPayment,
            (await confirmation.ConfirmAsync(reservation.Id, Guid.NewGuid(), default)).Outcome);

        using var anotherResponse = await harness.ReserveAsync(screeningId, "payment-booking-deadline", [seats[1]]);
        anotherResponse.EnsureSuccessStatusCode();
        var deadlineReservation = await anotherResponse.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions);
        Assert.NotNull(deadlineReservation);
        await harness.SetExpiredAsync(deadlineReservation.Id);
        Assert.Equal(ReservationConfirmationOutcome.Expired,
            (await confirmation.ConfirmAsync(deadlineReservation.Id, Guid.NewGuid(), default)).Outcome);
    }

    private static async Task<BookingPostgresTestHarness> CreateHarnessAsync(CatalogPostgresFixture database)
    {
        var harness = new BookingPostgresTestHarness(database);
        await harness.MigrateAsync();
        return harness;
    }

    private async Task<CatalogPostgresFixture> CreateIsolatedDatabaseAsync()
    {
        var database = new CatalogPostgresFixture(fixture.ConnectionString);
        await database.InitializeAsync();
        return database;
    }

    private static async Task<HttpResponseMessage> InitiateAsync(HttpClient client, Guid reservationId, string actor,
        long amount, string currency)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/reservations/{reservationId}")
        {
            Content = JsonContent.Create(new { amountMinor = amount, currency })
        };
        request.Headers.Add("X-Actor-Id", actor);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> GetPaymentAsync(HttpClient client, Guid paymentId, string actor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/payments/{paymentId}");
        request.Headers.Add("X-Actor-Id", actor);
        return await client.SendAsync(request);
    }

    private static async Task<bool> HasValidationCodeAsync(HttpResponseMessage response, string expected)
    {
        using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return problem.RootElement.TryGetProperty("validationCodes", out var codes) &&
            codes.EnumerateObject().SelectMany(field => field.Value.EnumerateArray())
                .Any(code => string.Equals(code.GetString(), expected, StringComparison.Ordinal));
    }

    private static async Task<long> CountForReservationAsync(string connectionString, string table, Guid reservationId)
    {
        var sql = table switch
        {
            "payments.intents" => "SELECT count(*) FROM payments.intents WHERE reservation_id = @id",
            "payments.jobs" => "SELECT count(*) FROM payments.jobs AS j JOIN payments.intents AS i ON i.id = j.payment_id WHERE i.reservation_id = @id",
            _ => throw new ArgumentOutOfRangeException(nameof(table))
        };
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", reservationId);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static WebApplicationFactory<Program> CreateWorkerHost(string connectionString, string gateway0Mode,
        string gateway1Mode = "capture", string gateway2Mode = "capture", TimeSpan? pollInterval = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Catalog", connectionString);
            builder.UseSetting("ConnectionStrings:Payments", connectionString);
            builder.UseSetting("Payments:Worker:Enabled", "true");
            builder.UseSetting("Payments:Worker:PollInterval", (pollInterval ?? TimeSpan.FromSeconds(1)).ToString("c"));
            builder.UseSetting("Payments:Worker:LeaseDuration", "00:00:05");
            builder.UseSetting("Payments:Worker:GatewayTimeout", "00:00:01");
            builder.UseSetting("Payments:Gateways:0:Mode", gateway0Mode);
            builder.UseSetting("Payments:Gateways:1:Mode", gateway1Mode);
            builder.UseSetting("Payments:Gateways:2:Mode", gateway2Mode);
        });

    private static async Task<PaymentDto> CreatePaymentAsync(BookingPostgresTestHarness harness, string actor)
    {
        var (screeningId, seats) = await harness.SeedSnapshotAsync(1);
        (await harness.InitializeAsync(screeningId)).EnsureSuccessStatusCode();
        using var reservationResponse = await harness.ReserveAsync(screeningId, actor, seats);
        reservationResponse.EnsureSuccessStatusCode();
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions);
        Assert.NotNull(reservation);
        using var admission = await InitiateAsync(harness.Client, reservation.Id, actor, 1000, "USD");
        Assert.Equal(HttpStatusCode.Accepted, admission.StatusCode);
        var payment = await admission.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        Assert.NotNull(payment);
        return payment;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout, string failureMessage)
    {
        using var deadline = new CancellationTokenSource(timeout);
        while (!deadline.IsCancellationRequested)
        {
            if (await condition()) return;
            try { await Task.Delay(TimeSpan.FromMilliseconds(50), deadline.Token); }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested) { break; }
        }
        Assert.Fail(failureMessage);
    }

    private static async Task<int> ReadPaymentStatusAsync(string connectionString, Guid paymentId) =>
        await ReadIntAsync(connectionString, "SELECT status FROM payments.intents WHERE id = @id", paymentId);

    private static async Task<int> ReadPaymentFailureCountAsync(string connectionString, Guid paymentId) =>
        await ReadIntAsync(connectionString, "SELECT failures FROM payments.jobs WHERE payment_id = @id", paymentId);

    private static async Task<long> ReadJobFenceAsync(string connectionString, Guid paymentId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT fence FROM payments.jobs WHERE payment_id = @id", connection);
        command.Parameters.AddWithValue("id", paymentId);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<Guid> ReadOperationIdAsync(string connectionString, Guid paymentId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT operation_id FROM payments.attempts WHERE payment_id = @id AND gateway_index = 0", connection);
        command.Parameters.AddWithValue("id", paymentId);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<Guid> ReadAttemptIdAsync(string connectionString, Guid paymentId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT id FROM payments.attempts WHERE payment_id = @id AND gateway_index = 0", connection);
        command.Parameters.AddWithValue("id", paymentId);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<int> ReadGatewayIndexAsync(string connectionString, Guid paymentId) =>
        await ReadIntAsync(connectionString, "SELECT gateway_index FROM payments.intents WHERE id = @id", paymentId);

    private static async Task<long> CountAttemptsAsync(string connectionString, Guid paymentId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM payments.attempts WHERE payment_id = @id", connection);
        command.Parameters.AddWithValue("id", paymentId);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<int> ReadSimulatorDecisionAsync(string connectionString, Guid operationId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT decision FROM payments.simulator_operations WHERE operation_id = @id", connection);
        command.Parameters.AddWithValue("id", operationId);
        return (int)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<int> ReadIntAsync(string connectionString, string sql, Guid paymentId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", paymentId);
        return (int)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<long> CountForOperationAsync(string connectionString, Guid operationId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM payments.simulator_operations WHERE operation_id = @id", connection);
        command.Parameters.AddWithValue("id", operationId);
        return (long)(await command.ExecuteScalarAsync())!;
    }

}
