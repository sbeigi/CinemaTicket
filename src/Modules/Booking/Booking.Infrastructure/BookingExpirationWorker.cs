using Booking.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Booking.Infrastructure;

internal sealed class BookingExpirationWorker(
    IServiceScopeFactory scopeFactory,
    BookingExpirationSettings settings,
    ILogger<BookingExpirationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = 0;
            try
            {
                for (; processed < settings.BatchSize && !stoppingToken.IsCancellationRequested; processed++)
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var expiration = scope.ServiceProvider.GetRequiredService<IReservationExpiration>();
                    if (!await expiration.ExpireNextAsync(stoppingToken)) break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Booking expiration batch failed after {ProcessedCount} reservations.", processed);
            }

            try
            {
                await using var cleanupScope = scopeFactory.CreateAsyncScope();
                await cleanupScope.ServiceProvider.GetRequiredService<IReservationIdempotencyCleanup>()
                    .DeleteExpiredAsync(settings.BatchSize, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Booking idempotency retention cleanup failed.");
            }

            try
            {
                await Task.Delay(settings.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
