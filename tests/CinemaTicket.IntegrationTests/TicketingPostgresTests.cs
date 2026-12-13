using Booking.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ticketing.Contracts;
using Ticketing.Infrastructure;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class TicketingPostgresTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Issuance_is_atomic_and_same_request_replays_with_one_ticket_per_seat()
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        var reservationId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var seats = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();
        await using var provider = await CreateProviderAsync(database, [(reservationId, paymentId, seats)]);
        using var scope = provider.CreateScope();
        var issuer = scope.ServiceProvider.GetRequiredService<ITicketIssuer>();
        var operationId = Guid.NewGuid();

        Assert.Equal(TicketIssuanceOutcome.Issued,
            await issuer.IssueAsync(operationId, reservationId, paymentId, default));
        Assert.Equal(TicketIssuanceOutcome.AlreadyIssued,
            await issuer.IssueAsync(operationId, reservationId, paymentId, default));

        Assert.Equal(1, await CountAsync(database.ConnectionString, "ticket_issuances"));
        Assert.Equal(seats.Length, await CountAsync(database.ConnectionString, "tickets"));
        Assert.Equal(seats.Order(), await TicketSeatsAsync(database.ConnectionString));
    }

    [Fact]
    public async Task Reusing_an_operation_or_payment_for_a_different_issuance_returns_conflict()
    {
        await using var database = await CreateIsolatedDatabaseAsync();
        var reservationA = Guid.NewGuid();
        var paymentA = Guid.NewGuid();
        var reservationB = Guid.NewGuid();
        var paymentB = Guid.NewGuid();
        var reservationC = Guid.NewGuid();
        await using var provider = await CreateProviderAsync(database,
        [
            (reservationA, paymentA, new[] { Guid.NewGuid() }),
            (reservationB, paymentB, new[] { Guid.NewGuid() }),
            (reservationC, paymentA, new[] { Guid.NewGuid() })
        ]);
        using var scope = provider.CreateScope();
        var issuer = scope.ServiceProvider.GetRequiredService<ITicketIssuer>();
        var operationId = Guid.NewGuid();

        Assert.Equal(TicketIssuanceOutcome.Rejected,
            await issuer.IssueAsync(operationId, reservationA, Guid.NewGuid(), default));
        Assert.Equal(TicketIssuanceOutcome.Issued,
            await issuer.IssueAsync(operationId, reservationA, paymentA, default));
        Assert.Equal(TicketIssuanceOutcome.Conflict,
            await issuer.IssueAsync(operationId, reservationB, paymentB, default));
        Assert.Equal(TicketIssuanceOutcome.Conflict,
            await issuer.IssueAsync(Guid.NewGuid(), reservationC, paymentA, default));

        Assert.Equal(1, await CountAsync(database.ConnectionString, "ticket_issuances"));
        Assert.Equal(1, await CountAsync(database.ConnectionString, "tickets"));
    }

    private async Task<CatalogPostgresFixture> CreateIsolatedDatabaseAsync()
    {
        var database = new CatalogPostgresFixture(fixture.ConnectionString);
        await database.InitializeAsync();
        return database;
    }

    private static async Task<ServiceProvider> CreateProviderAsync(CatalogPostgresFixture database,
        IReadOnlyList<(Guid ReservationId, Guid PaymentId, Guid[] SeatIds)> reservations)
    {
        await using (var db = CreateContext(database.ConnectionString))
            await db.Database.MigrateAsync();

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Ticketing"] = database.ConnectionString
        }).Build();
        var services = new ServiceCollection();
        services.AddTicketing(configuration);
        services.AddSingleton<IConfirmedReservationForTicketing>(new ConfirmedReservations(reservations));
        return services.BuildServiceProvider();
    }

    private static TicketingDbContext CreateContext(string connectionString) => new(
        new DbContextOptionsBuilder<TicketingDbContext>().UseNpgsql(connectionString,
            postgres => postgres.MigrationsHistoryTable(TicketingRegistration.MigrationsHistoryTable, TicketingDbContext.Schema)).Options);

    private static async Task<long> CountAsync(string connectionString, string table)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM ticketing.{table}", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<Guid[]> TicketSeatsAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT seat_id FROM ticketing.tickets ORDER BY seat_id", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var result = new List<Guid>();
        while (await reader.ReadAsync()) result.Add(reader.GetGuid(0));
        return result.ToArray();
    }

    private sealed class ConfirmedReservations(IReadOnlyList<(Guid ReservationId, Guid PaymentId, Guid[] SeatIds)> reservations)
        : IConfirmedReservationForTicketing
    {
        public Task<ConfirmedReservationForTicketing?> FindAsync(Guid reservationId, Guid paymentId, CancellationToken cancellationToken)
        {
            var confirmed = reservations.SingleOrDefault(x => x.ReservationId == reservationId && x.PaymentId == paymentId);
            return Task.FromResult(confirmed.ReservationId == Guid.Empty
                ? null
                : new ConfirmedReservationForTicketing(confirmed.ReservationId, confirmed.PaymentId, confirmed.SeatIds));
        }
    }
}
