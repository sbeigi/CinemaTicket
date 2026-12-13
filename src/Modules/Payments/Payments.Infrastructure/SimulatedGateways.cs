using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Payments.Domain;

namespace Payments.Infrastructure;

/// <summary>Executes one already-claimed provider operation against an idempotent simulator ledger.</summary>
internal interface IPaymentGatewaySimulator
{
    int GatewayIndex { get; }
    Task<GatewayDecision> ExecuteAsync(ChargeClaim claim, CancellationToken token);
}

public enum SimulatedGatewayMode
{
    Capture,
    PermanentlyUnavailable,
    Decline,
    TimeoutBeforeEffects,
    TimeoutAfterEffects
}

internal sealed record SimulatedGatewaySettings(SimulatedGatewayMode[] Modes);

internal sealed class SimulatedGateway0(IDbContextFactory<PaymentsDbContext> contexts, SimulatedGatewaySettings settings)
    : SimulatedGateway(0, contexts, settings);
internal sealed class SimulatedGateway1(IDbContextFactory<PaymentsDbContext> contexts, SimulatedGatewaySettings settings)
    : SimulatedGateway(1, contexts, settings);
internal sealed class SimulatedGateway2(IDbContextFactory<PaymentsDbContext> contexts, SimulatedGatewaySettings settings)
    : SimulatedGateway(2, contexts, settings);

internal abstract class SimulatedGateway(int gatewayIndex, IDbContextFactory<PaymentsDbContext> contexts,
    SimulatedGatewaySettings settings) : IPaymentGatewaySimulator
{
    public int GatewayIndex { get; } = gatewayIndex;

    public async Task<GatewayDecision> ExecuteAsync(ChargeClaim claim, CancellationToken token)
    {
        if (claim.GatewayIndex != GatewayIndex)
            throw new InvalidOperationException("The claimed operation belongs to another gateway.");

        var mode = settings.Modes[GatewayIndex];
        var decision = mode switch
        {
            SimulatedGatewayMode.Capture or SimulatedGatewayMode.TimeoutAfterEffects or SimulatedGatewayMode.TimeoutBeforeEffects => GatewayDecision.Captured,
            SimulatedGatewayMode.PermanentlyUnavailable => GatewayDecision.PermanentlyUnavailable,
            SimulatedGatewayMode.Decline => GatewayDecision.Declined,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        var (recorded, created) = await RecordOrReplayAsync(claim, decision,
            mode != SimulatedGatewayMode.TimeoutBeforeEffects, token);
        if (recorded == GatewayDecision.Unknown)
            return recorded;
        return mode == SimulatedGatewayMode.TimeoutAfterEffects && created && recorded == GatewayDecision.Captured
            ? GatewayDecision.Unknown
            : recorded;
    }

    private async Task<(GatewayDecision Decision, bool Created)> RecordOrReplayAsync(ChargeClaim claim, GatewayDecision decision,
        bool allowEffects, CancellationToken token)
    {
        await using var db = await contexts.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO payments.simulator_operations (gateway_index, operation_id, amount_minor, currency, decision)
            SELECT {GatewayIndex}, {claim.OperationId.Value}, {claim.AmountMinor}, {claim.Currency},
                   CASE WHEN clock_timestamp() >= {claim.ExpiresAtUtc} THEN 3 ELSE {(int)decision} END
            WHERE {allowEffects} OR clock_timestamp() >= {claim.ExpiresAtUtc}
            ON CONFLICT (gateway_index, operation_id) DO NOTHING
            """, token);

        var existing = await db.GatewayOperations.AsNoTracking().SingleOrDefaultAsync(
            x => x.GatewayIndex == GatewayIndex && x.OperationId == claim.OperationId, token);
        if (existing is null)
        {
            await transaction.CommitAsync(token);
            return (GatewayDecision.Unknown, false);
        }
        if (existing.AmountMinor != claim.AmountMinor || !string.Equals(existing.Currency, claim.Currency, StringComparison.Ordinal))
            throw new InvalidOperationException("A simulator operation was replayed with a different charge fingerprint.");

        await transaction.CommitAsync(token);
        return (existing.Decision, inserted == 1);
    }
}

public static class PaymentGatewaySimulationRegistration
{
    public static IServiceCollection AddPaymentGatewaySimulation(this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var modes = Enumerable.Range(0, 3)
            .Select(index => ParseMode(configuration[$"Payments:Gateways:{index}:Mode"], index))
            .ToArray();
        services.AddSingleton(new SimulatedGatewaySettings(modes));
        services.AddScoped<IPaymentGatewayWebhookInbox, PaymentGatewayWebhookInbox>();
        services.AddSingleton<GatewayCircuitRegistry>();
        services.AddSingleton<IPaymentGatewaySimulator, SimulatedGateway0>();
        services.AddSingleton<IPaymentGatewaySimulator, SimulatedGateway1>();
        services.AddSingleton<IPaymentGatewaySimulator, SimulatedGateway2>();

        if (ReadBoolean(configuration["Payments:Worker:Enabled"], false))
        {
            var leaseDuration = ReadDuration(configuration["Payments:Worker:LeaseDuration"], TimeSpan.FromSeconds(30),
                TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(5), "Payments:Worker:LeaseDuration");
            var gatewayTimeout = ReadDuration(configuration["Payments:Worker:GatewayTimeout"], TimeSpan.FromSeconds(5),
                TimeSpan.FromMilliseconds(100), TimeSpan.FromMinutes(1), "Payments:Worker:GatewayTimeout");
            if (leaseDuration <= gatewayTimeout)
                throw new InvalidOperationException("Configuration 'Payments:Worker:LeaseDuration' must exceed 'Payments:Worker:GatewayTimeout'.");

            var worker = new PaymentReconciliationSettings(
                ReadBoundedInt(configuration["Payments:Worker:BatchSize"], 25, 1, 200, "Payments:Worker:BatchSize"),
                ReadDuration(configuration["Payments:Worker:PollInterval"], TimeSpan.FromSeconds(2),
                    TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), "Payments:Worker:PollInterval"),
                leaseDuration,
                gatewayTimeout,
                ReadBoundedInt(configuration["Payments:Worker:CircuitFailureThreshold"], 3, 1, 20,
                    "Payments:Worker:CircuitFailureThreshold"),
                ReadDuration(configuration["Payments:Worker:CircuitCooldown"], TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5), "Payments:Worker:CircuitCooldown"));
            services.AddSingleton(worker);
            services.AddHostedService<PaymentReconciliationWorker>();
        }

        return services;
    }

    private static SimulatedGatewayMode ParseMode(string? raw, int index)
    {
        if (string.IsNullOrWhiteSpace(raw)) return SimulatedGatewayMode.Capture;
        return raw.Trim().ToLowerInvariant() switch
        {
            "capture" => SimulatedGatewayMode.Capture,
            "permanently-unavailable" or "unavailable" => SimulatedGatewayMode.PermanentlyUnavailable,
            "decline" or "declined" => SimulatedGatewayMode.Decline,
            "timeout-before-effects" => SimulatedGatewayMode.TimeoutBeforeEffects,
            "timeout-after-effects" => SimulatedGatewayMode.TimeoutAfterEffects,
            _ => throw new InvalidOperationException($"Configuration 'Payments:Gateways:{index}:Mode' is invalid.")
        };
    }

    private static TimeSpan ReadDuration(string? raw, TimeSpan defaultValue, TimeSpan minimum,
        TimeSpan maximum, string name)
    {
        var value = string.IsNullOrWhiteSpace(raw) ? defaultValue :
            TimeSpan.TryParse(raw, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : throw new InvalidOperationException($"Configuration '{name}' must be a valid TimeSpan.");
        if (value < minimum || value > maximum)
            throw new InvalidOperationException($"Configuration '{name}' is outside its supported range.");
        return value;
    }

    private static int ReadBoundedInt(string? raw, int defaultValue, int minimum, int maximum, string name)
    {
        var value = string.IsNullOrWhiteSpace(raw) ? defaultValue :
            int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : throw new InvalidOperationException($"Configuration '{name}' must be an integer.");
        if (value < minimum || value > maximum)
            throw new InvalidOperationException($"Configuration '{name}' is outside its supported range.");
        return value;
    }

    private static bool ReadBoolean(string? raw, bool defaultValue) => string.IsNullOrWhiteSpace(raw)
        ? defaultValue
        : bool.TryParse(raw, out var value)
            ? value
            : throw new InvalidOperationException("Configuration 'Payments:Worker:Enabled' must be true or false.");
}
