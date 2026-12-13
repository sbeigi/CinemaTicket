using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.TestHost;
using Npgsql;
using Scheduling.Infrastructure;
using Booking.Infrastructure;
using Payments.Infrastructure;
using Fulfillment.Infrastructure;
using Ticketing.Infrastructure;
using Xunit;

namespace CinemaTicket.IntegrationTests;

internal sealed class BookingPostgresTestHarness : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _factory;

    public HttpClient Client { get; }
    public CatalogPostgresFixture Database { get; }
    public IServiceProvider Services => _factory.Services;
    public RequestLogs Logs { get; } = new();
    public string EndpointName { get; } = $"cinematicket-tests-{Guid.NewGuid():N}";

    public BookingPostgresTestHarness(
        CatalogPostgresFixture database,
        IInterceptor? bookingInterceptor = null,
        bool messagingEnabled = false)
    {
        Database = database;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Catalog", database.ConnectionString);
            builder.UseSetting("ConnectionStrings:Scheduling", database.ConnectionString);
            builder.UseSetting("ConnectionStrings:Booking", database.ConnectionString);
            builder.UseSetting("Messaging:Enabled", messagingEnabled.ToString());
            builder.UseSetting("Messaging:EndpointName", EndpointName);
            builder.ConfigureLogging(logging => logging.AddProvider(Logs).SetMinimumLevel(LogLevel.Debug));
            if (bookingInterceptor is not null)
            {
                builder.ConfigureTestServices(services => services.ConfigureDbContext<BookingDbContext>(
                    (_, options) => options.AddInterceptors(bookingInterceptor)));
            }
        });
        Client = _factory.CreateClient();
    }

    public async Task MigrateAsync(string? bookingTargetMigration = null)
    {
        await using var scheduling = new SchedulingDbContext(new DbContextOptionsBuilder<SchedulingDbContext>()
            .UseNpgsql(Database.ConnectionString, p => p.MigrationsHistoryTable(SchedulingRegistration.MigrationsHistoryTable, SchedulingDbContext.Schema)).Options);
        await scheduling.Database.MigrateAsync();

        await using var booking = new BookingDbContext(new DbContextOptionsBuilder<BookingDbContext>()
            .UseNpgsql(Database.ConnectionString, p => p.MigrationsHistoryTable(BookingRegistration.MigrationsHistoryTable, BookingDbContext.Schema)).Options);
        await booking.Database.MigrateAsync(bookingTargetMigration);

        await using var payments = new PaymentsDbContext(new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseNpgsql(Database.ConnectionString, p => p.MigrationsHistoryTable(PaymentsRegistration.MigrationsHistoryTable, PaymentsDbContext.Schema)).Options);
        await payments.Database.MigrateAsync();

        await using var ticketing = new TicketingDbContext(new DbContextOptionsBuilder<TicketingDbContext>()
            .UseNpgsql(Database.ConnectionString, p => p.MigrationsHistoryTable(TicketingRegistration.MigrationsHistoryTable, TicketingDbContext.Schema)).Options);
        await ticketing.Database.MigrateAsync();

        await using var fulfillment = new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>()
            .UseNpgsql(Database.ConnectionString, p => p.MigrationsHistoryTable(FulfillmentRegistration.MigrationsHistoryTable, FulfillmentDbContext.Schema)).Options);
        await fulfillment.Database.MigrateAsync();
    }

    public async Task<(Guid ScreeningId, Guid[] SeatIds)> SeedSnapshotAsync(int count, IReadOnlyList<Guid>? requestedSeatIds = null)
    {
        var screeningId = Guid.NewGuid();
        var seatIds = requestedSeatIds?.ToArray() ?? Enumerable.Range(1, count).Select(_ => Guid.NewGuid()).ToArray();
        if (seatIds.Length != count || seatIds.Any(id => id == Guid.Empty) || seatIds.Distinct().Count() != count)
            throw new ArgumentException("The requested seat ids must be unique, non-empty, and match the requested count.", nameof(requestedSeatIds));
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var screening = new NpgsqlCommand("INSERT INTO scheduling.screenings (id, cinema_id, auditorium_id, movie_id, starts_at_utc, layout_version) VALUES (@id, @cinema, @auditorium, @movie, @starts, 1)", connection, transaction))
        {
            screening.Parameters.AddWithValue("id", screeningId);
            screening.Parameters.AddWithValue("cinema", Guid.NewGuid());
            screening.Parameters.AddWithValue("auditorium", Guid.NewGuid());
            screening.Parameters.AddWithValue("movie", Guid.NewGuid());
            screening.Parameters.AddWithValue("starts", DateTimeOffset.UtcNow.AddDays(1));
            await screening.ExecuteNonQueryAsync();
        }
        for (var index = 0; index < count; index++)
        {
            await using var seat = new NpgsqlCommand("INSERT INTO scheduling.screening_seats (screening_id, seat_id, number, row_number, position, category) VALUES (@screening, @seat, @number, @row, @position, @category)", connection, transaction);
            seat.Parameters.AddWithValue("screening", screeningId);
            seat.Parameters.AddWithValue("seat", seatIds[index]);
            seat.Parameters.AddWithValue("number", $"A{index + 1}");
            seat.Parameters.AddWithValue("row", 1);
            seat.Parameters.AddWithValue("position", index + 1);
            seat.Parameters.AddWithValue("category", "Standard");
            await seat.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        return (screeningId, seatIds);
    }

    public async Task<HttpResponseMessage> InitializeAsync(Guid screeningId, CancellationToken token = default) =>
        await Client.PostAsync($"/api/v1/booking/screenings/{screeningId}/inventory", null, token);

    public async Task<HttpResponseMessage> ReserveAsync(Guid screeningId, string actorId, IReadOnlyCollection<Guid> seatIds, CancellationToken token = default)
        => await ReserveAsync(screeningId, actorId, Guid.NewGuid().ToString("N"), seatIds, token);

    public async Task<HttpResponseMessage> ReserveAsync(Guid screeningId, string actorId, string idempotencyKey, IReadOnlyCollection<Guid> seatIds, CancellationToken token = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/booking/screenings/{screeningId}/reservations")
        {
            Content = JsonContent.Create(new { seatIds })
        };
        request.Headers.Add("X-Actor-Id", actorId);
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        return await Client.SendAsync(request, token);
    }

    public async Task<(long Reservations, long ReservationSeats)> CountReservationsAsync(Guid screeningId)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT (SELECT count(*) FROM booking.reservations WHERE screening_id = @screening), (SELECT count(*) FROM booking.reservation_seats WHERE screening_id = @screening)", connection);
        command.Parameters.AddWithValue("screening", screeningId);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return (reader.GetInt64(0), reader.GetInt64(1));
    }

    public async Task SetExpiredAsync(Guid reservationId)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE booking.reservations SET created_at_utc = clock_timestamp() - interval '2 minutes', expires_at_utc = clock_timestamp() - interval '1 minute' WHERE id = @id AND status = 0", connection);
        command.Parameters.AddWithValue("id", reservationId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    public async Task SetExpiredAtUtcAsync(Guid reservationId, DateTimeOffset expiresAtUtc)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE booking.reservations SET created_at_utc = @expires - interval '1 minute', expires_at_utc = @expires WHERE id = @id", connection);
        command.Parameters.AddWithValue("expires", expiresAtUtc);
        command.Parameters.AddWithValue("id", reservationId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    public async Task<DateTimeOffset> SetExpiryAfterDatabaseDelayAsync(Guid reservationId, TimeSpan delay)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE booking.reservations SET created_at_utc = clock_timestamp() - interval '1 minute', expires_at_utc = clock_timestamp() + @delay WHERE id = @id RETURNING expires_at_utc", connection);
        command.Parameters.AddWithValue("delay", delay);
        command.Parameters.AddWithValue("id", reservationId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return reader.GetFieldValue<DateTimeOffset>(0);
    }

    public async Task ChangeSnapshotAsync(Guid screeningId, Guid seatId)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var screening = new NpgsqlCommand("UPDATE scheduling.screenings SET layout_version = 2 WHERE id = @screening", connection, transaction))
        {
            screening.Parameters.AddWithValue("screening", screeningId);
            Assert.Equal(1, await screening.ExecuteNonQueryAsync());
        }
        await using (var seat = new NpgsqlCommand("UPDATE scheduling.screening_seats SET category = 'VIP' WHERE screening_id = @screening AND seat_id = @seat", connection, transaction))
        {
            seat.Parameters.AddWithValue("screening", screeningId);
            seat.Parameters.AddWithValue("seat", seatId);
            Assert.Equal(1, await seat.ExecuteNonQueryAsync());
        }
        await transaction.CommitAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();
}
