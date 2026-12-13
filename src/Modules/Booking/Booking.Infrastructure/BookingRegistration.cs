using System.Globalization;
using Booking.Application;
using Booking.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Booking.Infrastructure;

public static class BookingRegistration
{
    public const string ConnectionStringName = "Booking";
    public const string MigrationsHistoryTable = "__BookingMigrationsHistory";

    public static IServiceCollection AddBookingPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? configuration.GetConnectionString("Catalog");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("A Booking or Catalog connection string is required.");

        var duration = ReadDuration(configuration["Booking:Reservation:Duration"], TimeSpan.FromMinutes(5));
        services.AddSingleton(new BookingPersistenceOptions(duration));
        services.AddDbContext<BookingDbContext>(options => options
            .UseNpgsql(connectionString, postgres => postgres.MigrationsHistoryTable(MigrationsHistoryTable, BookingDbContext.Schema))
            // Host and worker boundaries log the exception with operation context.
            .ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.SaveChangesFailed, CoreEventId.QueryIterationFailed)));
        services.AddScoped<BookingStore>();
        services.AddScoped<IBookingStore>(provider => provider.GetRequiredService<BookingStore>());
        services.AddScoped<IReservationPaymentWindowReader, ReservationPaymentWindowReader>();
        services.AddScoped<IConfirmedReservationForTicketing, ConfirmedReservationForTicketingReader>();
        services.AddScoped<IReservationExpiration>(provider => provider.GetRequiredService<BookingStore>());
        services.AddScoped<IReservationIdempotencyCleanup>(provider => provider.GetRequiredService<BookingStore>());
        services.AddScoped<IBookingScreeningEventStore>(provider => provider.GetRequiredService<BookingStore>());

        if (ReadBoolean(configuration["Booking:Expiration:Enabled"], defaultValue: false))
        {
            var batchSize = ReadBoundedInt(configuration["Booking:Expiration:BatchSize"], 25, 1, BookingExpirationSettings.MaximumBatchSize, "Booking:Expiration:BatchSize");
            var pollInterval = ReadDuration(configuration["Booking:Expiration:PollInterval"], TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), "Booking:Expiration:PollInterval");
            services.AddSingleton(new BookingExpirationSettings(batchSize, pollInterval));
            services.AddHostedService<BookingExpirationWorker>();
        }

        return services;
    }

    private static TimeSpan ReadDuration(string? raw, TimeSpan defaultValue,
        TimeSpan? minimum = null, TimeSpan? maximum = null, string settingName = "Booking:Reservation:Duration")
    {
        var value = string.IsNullOrWhiteSpace(raw) ? defaultValue :
            TimeSpan.TryParse(raw, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : throw new InvalidOperationException($"Configuration '{settingName}' must be a valid TimeSpan.");
        if (value < (minimum ?? TimeSpan.FromSeconds(1)) || value > (maximum ?? TimeSpan.FromMinutes(30)))
            throw new InvalidOperationException($"Configuration '{settingName}' is outside its supported range.");
        return value;
    }

    private static int ReadBoundedInt(string? raw, int defaultValue, int minimum, int maximum, string settingName)
    {
        var value = string.IsNullOrWhiteSpace(raw) ? defaultValue :
            int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : throw new InvalidOperationException($"Configuration '{settingName}' must be an integer.");
        if (value < minimum || value > maximum)
            throw new InvalidOperationException($"Configuration '{settingName}' is outside its supported range.");
        return value;
    }

    private static bool ReadBoolean(string? raw, bool defaultValue) => string.IsNullOrWhiteSpace(raw)
        ? defaultValue
        : bool.TryParse(raw, out var value)
            ? value
            : throw new InvalidOperationException("Configuration 'Booking:Expiration:Enabled' must be true or false.");
}

internal sealed record BookingPersistenceOptions(TimeSpan ReservationDuration);
internal sealed record BookingExpirationSettings(int BatchSize, TimeSpan PollInterval)
{
    public const int MaximumBatchSize = 200;
}

public interface IReservationIdempotencyCleanup
{
    Task<int> DeleteExpiredAsync(int batchSize, CancellationToken token);
}
