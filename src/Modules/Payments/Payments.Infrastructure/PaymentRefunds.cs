using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Payments.Contracts;
using Payments.Domain;

namespace Payments.Infrastructure;

internal sealed record SimulatedRefundSettings(bool TimeoutBeforeEffects, bool TimeoutAfterEffects);

internal sealed record RefundClaim(Guid OperationId, Guid RefundId, PaymentId PaymentId, Guid ReservationId,
    int GatewayIndex, ProviderOperationId ProviderOperationId, long AmountMinor, string Currency);

internal sealed class PaymentRefunds(IDbContextFactory<PaymentsDbContext> contexts, SimulatedRefundSettings settings)
    : IPaymentRefunds
{
    public async Task<PaymentRefundOutcome> RefundAsync(Guid operationId, Guid paymentId, Guid reservationId,
        CancellationToken token)
    {
        if (operationId == Guid.Empty || paymentId == Guid.Empty || reservationId == Guid.Empty)
            return PaymentRefundOutcome.Rejected;

        var claim = await PrepareAsync(operationId, paymentId, reservationId, token);
        if (claim is null)
            return PaymentRefundOutcome.Rejected;

        if (await HasEffectAsync(claim, token))
            return await CompleteAsync(claim, token);

        if (settings.TimeoutBeforeEffects)
            return PaymentRefundOutcome.Retry;

        var created = await ApplyExternalEffectAsync(claim, token);
        if (!created)
        {
            // Another invocation may have committed the same provider effect. Its durable row
            // is authoritative; fingerprint validation occurs in ApplyExternalEffectAsync.
            return await CompleteAsync(claim, token);
        }

        if (settings.TimeoutAfterEffects)
            return PaymentRefundOutcome.Retry;

        return await CompleteAsync(claim, token);
    }

    private async Task<RefundClaim?> PrepareAsync(Guid operationId, Guid paymentId, Guid reservationId,
        CancellationToken token)
    {
        await using var db = await contexts.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var id = new PaymentId(paymentId);
        var jobs = await db.Jobs.FromSqlInterpolated(
            $"SELECT * FROM payments.jobs WHERE payment_id = {paymentId} FOR UPDATE").ToListAsync(token);
        var job = jobs.SingleOrDefault();
        var intent = await db.Intents.SingleOrDefaultAsync(x => x.Id == id, token);
        if (job is null || intent is null || intent.ReservationId != reservationId ||
            intent.Status != PaymentStatus.Captured ||
            job.BookingDisposition is PaymentBookingDisposition.Pending or PaymentBookingDisposition.Confirmed)
        {
            await transaction.CommitAsync(token);
            return null;
        }

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({operationId.ToString("N")}, 0))", token);
        var operationOwner = await db.Refunds.AsNoTracking()
            .SingleOrDefaultAsync(x => x.OperationId == operationId, token);
        if (operationOwner is not null && operationOwner.PaymentId != id)
        {
            await transaction.CommitAsync(token);
            return null;
        }

        var existing = await db.Refunds.SingleOrDefaultAsync(x => x.PaymentId == id, token);
        if (existing is not null)
        {
            await transaction.CommitAsync(token);
            return existing.OperationId == operationId && existing.ReservationId == reservationId
                ? new RefundClaim(existing.OperationId, existing.RefundId, existing.PaymentId, existing.ReservationId,
                    existing.GatewayIndex, existing.ProviderOperationId, existing.AmountMinor, existing.Currency)
                : null;
        }

        // The captured charge's provider operation must still be present in the simulator ledger.
        var attempt = await db.Attempts.SingleOrDefaultAsync(
            x => x.PaymentId == id && x.GatewayIndex == intent.GatewayIndex, token);
        if (attempt is null)
        {
            await transaction.CommitAsync(token);
            return null;
        }
        var charge = await db.GatewayOperations.AsNoTracking().SingleOrDefaultAsync(
            x => x.GatewayIndex == intent.GatewayIndex && x.OperationId == attempt.OperationId, token);
        if (charge is null || charge.Decision != GatewayDecision.Captured ||
            charge.AmountMinor != intent.AmountMinor || charge.Currency != intent.Currency)
        {
            await transaction.CommitAsync(token);
            return null;
        }

        var claim = new RefundClaim(operationId, Guid.CreateVersion7(), id, reservationId, intent.GatewayIndex,
            attempt.OperationId, intent.AmountMinor, intent.Currency);
        db.Refunds.Add(new PaymentRefund
        {
            PaymentId = id,
            OperationId = operationId,
            RefundId = claim.RefundId,
            ReservationId = reservationId,
            GatewayIndex = claim.GatewayIndex,
            ProviderOperationId = claim.ProviderOperationId,
            AmountMinor = claim.AmountMinor,
            Currency = claim.Currency,
            Status = 0
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return claim;
    }

    private async Task<bool> HasEffectAsync(RefundClaim claim, CancellationToken token)
    {
        await using var db = await contexts.CreateDbContextAsync(token);
        var effect = await db.SimulatedRefundOperations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.RefundId == claim.RefundId, token);
        if (effect is null)
            return false;
        ValidateEffect(effect, claim);
        return true;
    }

    private async Task<bool> ApplyExternalEffectAsync(RefundClaim claim, CancellationToken token)
    {
        await using var db = await contexts.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var existing = await db.SimulatedRefundOperations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.RefundId == claim.RefundId, token);
        if (existing is not null)
        {
            ValidateEffect(existing, claim);
            await transaction.CommitAsync(token);
            return false;
        }

        // This separate transaction is the simulated provider boundary. The original charge
        // operation and provider are retained in the receipt for strict replay compatibility.
        db.SimulatedRefundOperations.Add(new SimulatedRefundOperation
        {
            RefundId = claim.RefundId,
            GatewayIndex = claim.GatewayIndex,
            ProviderOperationId = claim.ProviderOperationId,
            AmountMinor = claim.AmountMinor,
            Currency = claim.Currency
        });
        try
        {
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return true;
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(token);
            db.ChangeTracker.Clear();
            var raced = await db.SimulatedRefundOperations.AsNoTracking()
                .SingleOrDefaultAsync(x => x.RefundId == claim.RefundId, token);
            if (raced is null)
                throw;
            ValidateEffect(raced, claim);
            return false;
        }
    }

    private async Task<PaymentRefundOutcome> CompleteAsync(RefundClaim claim, CancellationToken token)
    {
        await using var db = await contexts.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var refund = await db.Refunds.SingleOrDefaultAsync(x => x.PaymentId == claim.PaymentId, token);
        if (refund is null || refund.OperationId != claim.OperationId || refund.RefundId != claim.RefundId)
        {
            await transaction.CommitAsync(token);
            return PaymentRefundOutcome.Rejected;
        }

        var effect = await db.SimulatedRefundOperations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.RefundId == claim.RefundId, token);
        if (effect is null)
        {
            await transaction.CommitAsync(token);
            return PaymentRefundOutcome.Retry;
        }
        ValidateEffect(effect, claim);
        refund.Status = 1;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return PaymentRefundOutcome.Refunded;
    }

    private static void ValidateEffect(SimulatedRefundOperation effect, RefundClaim claim)
    {
        if (effect.GatewayIndex != claim.GatewayIndex || effect.ProviderOperationId != claim.ProviderOperationId ||
            effect.AmountMinor != claim.AmountMinor || !string.Equals(effect.Currency, claim.Currency, StringComparison.Ordinal))
            throw new InvalidOperationException("A simulated refund was replayed with a different payment fingerprint.");
    }
}

internal static class SimulatedRefundRegistration
{
    public static IServiceCollection AddSimulatedRefunds(this IServiceCollection services, IConfiguration configuration)
    {
        var mode = configuration["Payments:Refunds:Mode"]?.Trim().ToLowerInvariant();
        var settings = mode switch
        {
            null or "capture" or "refund" => new SimulatedRefundSettings(false, false),
            "timeout-before-effects" => new SimulatedRefundSettings(true, false),
            "timeout-after-effects" => new SimulatedRefundSettings(false, true),
            _ => throw new InvalidOperationException("Configuration 'Payments:Refunds:Mode' is invalid.")
        };
        services.AddSingleton(settings);
        services.AddScoped<IPaymentRefunds, PaymentRefunds>();
        return services;
    }
}
