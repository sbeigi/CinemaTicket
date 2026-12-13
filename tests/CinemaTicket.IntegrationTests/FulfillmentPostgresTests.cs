using System.Security.Cryptography;
using Fulfillment.Application;
using Fulfillment.Domain;
using Fulfillment.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class FulfillmentPostgresTests(CatalogPostgresFixture server)
{
    [Fact]
    public async Task Signals_are_atomic_deduplicated_order_independent_and_recoverable_after_restart()
    {
        await using var database = new CatalogPostgresFixture(server.ConnectionString);
        await database.InitializeAsync();
        await using var schema = new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>()
            .UseNpgsql(database.ConnectionString,
                options => options.MigrationsHistoryTable(FulfillmentRegistration.MigrationsHistoryTable, FulfillmentDbContext.Schema))
            .Options);
        await schema.Database.MigrateAsync();

        var services = new ServiceCollection();
        services.AddFulfillmentPersistence(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:Fulfillment"] = database.ConnectionString }).Build());
        await using var provider = services.BuildServiceProvider();

        var reservation = Guid.NewGuid();
        var payment = Guid.NewGuid();
        var captured = Signal(reservation, payment, FulfillmentSignalKind.PaymentCaptured);
        var confirmed = Signal(reservation, payment, FulfillmentSignalKind.BookingConfirmed);

        await using (var scope = provider.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IFulfillmentStore>();
            Assert.True((await store.ObserveAsync(confirmed, default)).IsSuccess);
            Assert.True((await store.ObserveAsync(captured, default)).IsSuccess);
            Assert.True((await store.ObserveAsync(confirmed, default)).IsSuccess);
        }

        Assert.Equal(1L, await ScalarAsync(database.ConnectionString,
            "SELECT count(*) FROM fulfillment.inbox WHERE message_id = @id", confirmed.MessageId));
        Assert.Equal(1L, await ScalarAsync(database.ConnectionString,
            "SELECT count(*) FROM fulfillment.jobs WHERE reservation_id = @id", reservation));
        Assert.Equal(2, await ScalarAsync(database.ConnectionString,
            "SELECT state FROM fulfillment.processes WHERE reservation_id = @id", reservation));

        var owner = Guid.NewGuid();
        FulfillmentClaim claim;
        await using (var scope = provider.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IFulfillmentStore>();
            claim = Assert.IsType<FulfillmentClaim>(await store.ClaimAsync(owner, TimeSpan.FromSeconds(20), default));
            Assert.Equal(FulfillmentEffect.IssueTickets, claim.Effect);
        }

        await using (var restartedScope = provider.CreateAsyncScope())
        {
            var restarted = restartedScope.ServiceProvider.GetRequiredService<IFulfillmentStore>();
            await restarted.FinishAsync(claim, FulfillmentWorkOutcome.Completed, default);
            Assert.Null(await restarted.ClaimAsync(Guid.NewGuid(), TimeSpan.FromSeconds(20), default));
        }

        Assert.Equal(4, await ScalarAsync(database.ConnectionString,
            "SELECT state FROM fulfillment.processes WHERE reservation_id = @id", reservation));
        Assert.Equal(1L, await ScalarAsync(database.ConnectionString,
            "SELECT count(*) FROM fulfillment.inbox WHERE message_id = @id", captured.MessageId));
    }

    [Fact]
    public async Task Conflicting_and_concurrent_payment_signals_do_not_schedule_duplicate_work()
    {
        await using var database = new CatalogPostgresFixture(server.ConnectionString);
        await database.InitializeAsync();
        await using var schema = new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>()
            .UseNpgsql(database.ConnectionString,
                options => options.MigrationsHistoryTable(FulfillmentRegistration.MigrationsHistoryTable, FulfillmentDbContext.Schema))
            .Options);
        await schema.Database.MigrateAsync();

        var services = new ServiceCollection();
        services.AddFulfillmentPersistence(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:Fulfillment"] = database.ConnectionString }).Build());
        await using var provider = services.BuildServiceProvider();

        var reservation = Guid.NewGuid();
        var payment = Guid.NewGuid();
        var first = Signal(reservation, payment, FulfillmentSignalKind.BookingConfirmed);
        var contenders = Enumerable.Range(0, 8).Select(_ => Signal(reservation, payment,
            FulfillmentSignalKind.BookingConfirmed)).ToArray();

        await using (var scope = provider.CreateAsyncScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<IFulfillmentStore>()
                .ObserveAsync(first, default)).IsSuccess);

        var results = await Task.WhenAll(contenders.Select(async signal =>
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IFulfillmentStore>().ObserveAsync(signal, default);
        }));
        Assert.All(results, result => Assert.True(result.IsSuccess));

        var conflict = Signal(reservation, Guid.NewGuid(), FulfillmentSignalKind.PaymentCaptured);
        await using (var scope = provider.CreateAsyncScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<IFulfillmentStore>()
                .ObserveAsync(conflict, default)).IsFailure);

        Assert.Equal(1L, await ScalarAsync(database.ConnectionString,
            "SELECT count(*) FROM fulfillment.jobs WHERE reservation_id = @id", reservation));
        Assert.Equal(0L, await ScalarAsync(database.ConnectionString,
            "SELECT count(*) FROM fulfillment.inbox WHERE message_id = @id", conflict.MessageId));
    }

    private static ObserveFulfillmentSignal Signal(Guid reservation, Guid? payment, FulfillmentSignalKind kind)
    {
        var fingerprint = SHA256.HashData(Guid.NewGuid().ToByteArray());
        return new ObserveFulfillmentSignal(Guid.NewGuid(), reservation, payment, kind, fingerprint);
    }

    private static async Task<long> ScalarAsync(string connectionString, string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }
}
