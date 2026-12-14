using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CinemaTicket.Infrastructure.Messaging;

public sealed record OutboxRetentionOptions(TimeSpan Horizon, int BatchSize, TimeSpan PollInterval);

public sealed class OutboxRetentionWorker(IServiceScopeFactory scopes, OutboxRetentionOptions options,
    ILogger<OutboxRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await using var scope = scopes.CreateAsyncScope();
            foreach (var store in scope.ServiceProvider.GetServices<PostgresOutbox>())
            {
                try
                {
                    var deleted = await store.DeletePublishedBeforeAsync(options.Horizon, options.BatchSize, stoppingToken);
                    if (deleted > 0)
                        logger.LogInformation("Outbox retention removed {Count} published messages from {Schema}", deleted, store.Schema);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Outbox retention failed for {Schema}", store.Schema);
                }
            }

            try
            {
                await Task.Delay(options.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
