using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CinemaTicket.Infrastructure.Messaging;
using Payments.Domain;

namespace Payments.Infrastructure;

internal sealed record PaymentReconciliationSettings(int BatchSize, TimeSpan PollInterval, TimeSpan LeaseDuration,
    TimeSpan GatewayTimeout, int CircuitFailureThreshold, TimeSpan CircuitCooldown);

internal sealed class GatewayCircuitRegistry
{
    private readonly object _sync = new();
    private readonly CircuitState[] _states = [new(), new(), new()];

    public bool TryEnter(int gatewayIndex, DateTimeOffset now)
    {
        lock (_sync)
        {
            var state = _states[gatewayIndex];
            if (state.HalfOpenInFlight) return false;
            if (state.OpenUntil is null) return true;
            if (now < state.OpenUntil) return false;
            // Admit only one probe after cooldown; another host or worker can still share this singleton.
            state.HalfOpenInFlight = true;
            return true;
        }
    }

    public void AbandonProbe(int gatewayIndex)
    {
        lock (_sync)
        {
            var state = _states[gatewayIndex];
            if (state.OpenUntil is not null && state.HalfOpenInFlight)
                state.HalfOpenInFlight = false;
        }
    }

    public void Record(int gatewayIndex, GatewayDecision decision, DateTimeOffset now,
        PaymentReconciliationSettings settings)
    {
        lock (_sync)
        {
            var state = _states[gatewayIndex];
            if (decision != GatewayDecision.Unknown)
            {
                state.Failures = 0;
                state.OpenUntil = null;
                state.HalfOpenInFlight = false;
                return;
            }

            state.Failures++;
            if (state.Failures >= settings.CircuitFailureThreshold || state.HalfOpenInFlight)
                state.OpenUntil = now + settings.CircuitCooldown;
            state.HalfOpenInFlight = false;
        }
    }

    private sealed class CircuitState
    {
        public int Failures { get; set; }
        public DateTimeOffset? OpenUntil { get; set; }
        public bool HalfOpenInFlight { get; set; }
    }
}

internal sealed class PaymentReconciliationWorker(IServiceScopeFactory scopeFactory,
    IEnumerable<IPaymentGatewaySimulator> gateways, GatewayCircuitRegistry circuits,
    PaymentReconciliationSettings settings, ILogger<PaymentReconciliationWorker> logger) : BackgroundService
{
    private static readonly Meter Meter = new("CinemaTicket.Payments.Reconciliation");
    private static readonly ConcurrentDictionary<string, ReconciliationBacklog> Backlog = new();
    private static readonly ObservableGauge<long> Pending = Meter.CreateObservableGauge("payment.reconciliation.pending.count",
        () => TelemetryGuard.Observe(() => Backlog.Select(x => new Measurement<long>(x.Value.Pending, new KeyValuePair<string, object?>("schema", x.Key)))));
    private static readonly ObservableGauge<long> Running = Meter.CreateObservableGauge("payment.reconciliation.running.count",
        () => TelemetryGuard.Observe(() => Backlog.Select(x => new Measurement<long>(x.Value.Running, new KeyValuePair<string, object?>("schema", x.Key)))));
    private static readonly ObservableGauge<double> PendingAge = Meter.CreateObservableGauge("payment.reconciliation.pending.oldest_age",
        () => TelemetryGuard.Observe(() => Backlog.Select(x => new Measurement<double>(x.Value.OldestPendingAgeSeconds, new KeyValuePair<string, object?>("schema", x.Key)))), "s");
    private readonly IReadOnlyDictionary<int, IPaymentGatewaySimulator> _gateways = gateways.ToDictionary(x => x.GatewayIndex);
    private readonly Guid _owner = Guid.CreateVersion7();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = 0;
            var backlogRefreshed = false;
            while (processed < settings.BatchSize && !stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var store = scope.ServiceProvider.GetRequiredService<PaymentStore>();
                    if (!backlogRefreshed)
                    {
                        await TelemetryGuard.ReadBacklogAsync(store.ReadReconciliationBacklogAsync,
                            backlog => Backlog["payments"] = backlog, stoppingToken);
                        backlogRefreshed = true;
                    }
                    var claim = await store.ClaimAsync(_owner, settings.LeaseDuration, stoppingToken);
                    if (claim is null) break;
                    processed++;
                    await ProcessAsync(store, claim, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Payment reconciliation poll failed");
                    break;
                }
            }

            if (processed == 0)
            {
                try { await Task.Delay(settings.PollInterval, stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            }
        }
    }

    private async Task ProcessAsync(PaymentStore store, ChargeClaim claim, CancellationToken stoppingToken)
    {
        GatewayDecision decision;
        var gatewayCalled = false;
        if (!_gateways.TryGetValue(claim.GatewayIndex, out var gateway))
            throw new InvalidOperationException("No simulator is registered for the claimed gateway.");

        if (!circuits.TryEnter(claim.GatewayIndex, DateTimeOffset.UtcNow))
        {
            decision = GatewayDecision.Unknown;
        }
        else
        {
            gatewayCalled = true;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(settings.GatewayTimeout);
            try
            {
                decision = await gateway.ExecuteAsync(claim, timeout.Token);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                decision = GatewayDecision.Unknown;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                circuits.AbandonProbe(claim.GatewayIndex);
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Payment gateway call failed for payment {PaymentId}, gateway {GatewayIndex}, operation {OperationId}",
                    claim.PaymentId.Value, claim.GatewayIndex, claim.OperationId.Value);
                decision = GatewayDecision.Unknown;
            }
        }

        if (gatewayCalled)
            circuits.Record(claim.GatewayIndex, decision, DateTimeOffset.UtcNow, settings);
        await store.CompleteAsync(claim, decision, gatewayCount: 3, stoppingToken);
    }
}
