using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CinemaTicket.Infrastructure.Messaging;

public interface IOutboxTransport
{
    Task PublishAsync(OutboxClaim claim, CancellationToken token);
}

public sealed class OutboxPublishException(OutboxFailure failure) : Exception(failure.ToString())
{
    public OutboxFailure Failure { get; } = failure;
}

public sealed record OutboxPublisherOptions(int BatchSize, int Concurrency, TimeSpan PollInterval,
    TimeSpan PublishTimeout, TimeSpan LeaseDuration);

public sealed class OutboxPublisher(IServiceScopeFactory scopes, OutboxPublisherOptions options,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    private static readonly Meter Meter = new("CinemaTicket.Messaging.Outbox");
    private static readonly Counter<long> Published = Meter.CreateCounter<long>("outbox.publish.published");
    private static readonly Counter<long> Failures = Meter.CreateCounter<long>("outbox.publish.failed");
    private static readonly ConcurrentDictionary<string, OutboxBacklog> Backlogs = new(StringComparer.Ordinal);
    private static readonly ObservableGauge<long> BacklogCount = Meter.CreateObservableGauge("outbox.backlog.count",
        () => TelemetryGuard.Observe(() => Backlogs.Select(x => new Measurement<long>(x.Value.Count, new KeyValuePair<string, object?>("schema", x.Key)))));
    private static readonly ObservableGauge<double> BacklogAge = Meter.CreateObservableGauge("outbox.backlog.oldest_age",
        () => TelemetryGuard.Observe(() => Backlogs.Select(x => new Measurement<double>(x.Value.OldestAgeSeconds, new KeyValuePair<string, object?>("schema", x.Key)))), "s");
    private readonly Guid _owner = Guid.NewGuid();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await using var scope = scopes.CreateAsyncScope();
            var stores = scope.ServiceProvider.GetServices<PostgresOutbox>();
            foreach (var store in stores)
            {
                try
                {
                    await TelemetryGuard.ReadBacklogAsync(store.ReadBacklogAsync,
                        backlog => Backlogs[store.Schema] = backlog, stoppingToken);
                    await ProcessBatchAsync(store, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Outbox poll failed for {Schema}", store.Schema);
                }
            }

            logger.LogTrace(new EventId(1, "OutboxPollDelay"), "Outbox completed its polling pass and will wait {PollInterval}", options.PollInterval);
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

    private async Task ProcessBatchAsync(PostgresOutbox store, CancellationToken token)
    {
        // A claim wave contains only work that can attempt publication immediately.
        var remaining = options.BatchSize;
        while (remaining > 0)
        {
            var requested = Math.Min(remaining, options.Concurrency);
            var claims = await store.ClaimAsync(_owner, requested, options.LeaseDuration, token);
            await Task.WhenAll(claims.Select(claim => PublishOneAsync(store, claim, token)));
            if (claims.Count < requested)
                break;

            remaining -= claims.Count;
        }
    }

    private async Task PublishOneAsync(PostgresOutbox store, OutboxClaim claim, CancellationToken token)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var transport = scope.ServiceProvider.GetRequiredService<IOutboxTransport>();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(options.PublishTimeout);
            try
            {
                await transport.PublishAsync(claim, timeout.Token);
                timeout.Token.ThrowIfCancellationRequested();
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                var failure = exception switch
                {
                    OutboxPublishException publish => publish.Failure,
                    OperationCanceledException when timeout.IsCancellationRequested => OutboxFailure.Timeout,
                    _ => OutboxFailure.Transport
                };
                TelemetryGuard.Record(() => Failures.Add(1, new KeyValuePair<string, object?>("schema", store.Schema)));
                logger.LogWarning("Outbox publication missed confirmation for {MessageId} in {Schema}, attempt {Attempt}, reason {Failure} ({FailureType})",
                    claim.MessageId, store.Schema, claim.AttemptCount, failure, exception.GetType().Name);
                await store.RecordFailureAsync(claim, failure, token);
                return;
            }

            if (!await store.MarkPublishedAsync(claim, token))
                logger.LogWarning("Outbox confirmation arrived without a valid lease for {MessageId} in {Schema}",
                    claim.MessageId, store.Schema);
            else
                TelemetryGuard.Record(() => Published.Add(1, new KeyValuePair<string, object?>("schema", store.Schema)));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Shutdown leaves the durable claim recoverable after expiry.
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Outbox could not finalize claim for {MessageId} in {Schema}",
                claim.MessageId, store.Schema);
        }
    }
}
