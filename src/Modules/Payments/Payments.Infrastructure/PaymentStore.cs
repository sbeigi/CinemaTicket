using CinemaTicket.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Payments.Application;
using Payments.Contracts;
using Payments.Domain;

namespace Payments.Infrastructure;

internal sealed record ChargeClaim(PaymentId PaymentId, PaymentAttemptId AttemptId, ProviderOperationId OperationId,
    int GatewayIndex, long AmountMinor, string Currency, DateTimeOffset ExpiresAtUtc, Guid Owner, long Fence);
internal sealed record ReconciliationBacklog(long Pending, long Running, double OldestPendingAgeSeconds);

internal sealed class PaymentStore(PaymentsDbContext db) : IPaymentIntents
{
    internal async Task<ReconciliationBacklog> ReadReconciliationBacklogAsync(CancellationToken token)
    {
        var rows = await db.Database.SqlQuery<ReconciliationBacklog>($"""
            SELECT count(*) FILTER (WHERE lease_owner IS NULL AND next_run_at IS NOT NULL) AS "Pending",
                   count(*) FILTER (WHERE lease_owner IS NOT NULL) AS "Running",
                   COALESCE(GREATEST(0, EXTRACT(EPOCH FROM (clock_timestamp() - min(next_run_at)
                       FILTER (WHERE lease_owner IS NULL AND next_run_at IS NOT NULL)))::double precision), 0) AS "OldestPendingAgeSeconds"
            FROM payments.jobs
            """).SingleAsync(token);
        return rows;
    }

    public Task<PaymentDto?> FindAdmissionAsync(Guid reservationId, string actorId, CancellationToken token) =>
        db.Intents.AsNoTracking().Where(x => x.ReservationId == reservationId && x.ActorId == actorId)
            .Select(x => new PaymentDto(x.Id.Value, x.ReservationId, x.AmountMinor, x.Currency,
                PaymentStatus.Pending, PaymentBookingDisposition.Pending))
            .SingleOrDefaultAsync(token);

    public Task<PaymentDto?> FindAsync(Guid paymentId, string actorId, CancellationToken token) =>
        FindVisibleAsync(db.Intents.Where(x => x.Id == new PaymentId(paymentId) && x.ActorId == actorId), token);

    private Task<PaymentDto?> FindVisibleAsync(IQueryable<PaymentIntent> filteredIntents, CancellationToken token) =>
        (from intent in filteredIntents.AsNoTracking()
         join job in db.Jobs.AsNoTracking() on intent.Id equals job.PaymentId
         select new PaymentDto(intent.Id.Value, intent.ReservationId, intent.AmountMinor, intent.Currency,
             intent.Status, job.BookingDisposition)).SingleOrDefaultAsync(token);

    public async Task<PaymentDto?> AdmitAsync(PaymentIntent intent, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO payments.intents (id, reservation_id, actor_id, amount_minor, currency, expires_at_utc, status, gateway_index)
                SELECT {intent.Id.Value}, {intent.ReservationId}, {intent.ActorId}, {intent.AmountMinor}, {intent.Currency},
                       {intent.ExpiresAtUtc}, 0, 0 WHERE clock_timestamp() < {intent.ExpiresAtUtc}
                ON CONFLICT (reservation_id) DO NOTHING
                """, token);
            if (inserted == 1)
            {
                db.Jobs.Add(new PaymentJob { PaymentId = intent.Id, NextRunAt = await ClockAsync(token) });
                await db.SaveChangesAsync(token);
            }

            var payment = await FindAdmissionAsync(intent.ReservationId, intent.ActorId, token);
            await transaction.CommitAsync(token);
            return payment;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    public async Task<ChargeClaim?> ClaimAsync(Guid owner, TimeSpan lease, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var candidates = await db.Jobs.FromSqlRaw("""
                SELECT * FROM payments.jobs
                WHERE next_run_at <= clock_timestamp() AND (lease_until IS NULL OR lease_until <= clock_timestamp())
                ORDER BY next_run_at, payment_id LIMIT 1 FOR UPDATE SKIP LOCKED
                """).ToListAsync(token);
            var job = candidates.SingleOrDefault();
            if (job is null)
                return null;

            var intent = await db.Intents.SingleAsync(x => x.Id == job.PaymentId, token);
            var attempt = await db.Attempts.SingleOrDefaultAsync(x => x.PaymentId == intent.Id && x.GatewayIndex == intent.GatewayIndex, token);
            if (attempt is null)
            {
                attempt = new PaymentAttempt
                {
                    Id = new PaymentAttemptId(Guid.CreateVersion7()),
                    PaymentId = intent.Id,
                    GatewayIndex = intent.GatewayIndex,
                    OperationId = new ProviderOperationId(Guid.CreateVersion7())
                };
                db.Attempts.Add(attempt);
            }

            job.LeaseOwner = owner;
            job.LeaseUntil = await ClockAsync(token) + lease;
            job.Fence++;
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return new ChargeClaim(intent.Id, attempt.Id, attempt.OperationId, attempt.GatewayIndex, intent.AmountMinor,
                intent.Currency, intent.ExpiresAtUtc, owner, job.Fence);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    public async Task CompleteAsync(ChargeClaim claim, GatewayDecision decision, int gatewayCount, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var job = await LockJobAsync(claim.PaymentId, token);
            var now = await ClockAsync(token);
            if (job.LeaseOwner != claim.Owner || job.Fence != claim.Fence || job.LeaseUntil <= now)
                return;

            var intent = await db.Intents.SingleAsync(x => x.Id == claim.PaymentId, token);
            var attempt = await db.Attempts.SingleAsync(x => x.Id == claim.AttemptId, token);
            if (intent.GatewayIndex != attempt.GatewayIndex || attempt.OperationId != claim.OperationId)
                throw new InvalidOperationException("Current gateway attempt does not match the claimed operation.");

            attempt.Decision = decision;
            intent.Apply(decision, gatewayCount, now);
            job.LeaseOwner = null;
            job.LeaseUntil = null;
            switch (intent.Status)
            {
                case PaymentStatus.Unknown:
                    job.Failures = Math.Min(job.Failures + 1, 7);
                    job.NextRunAt = now + TimeSpan.FromSeconds(Math.Pow(2, job.Failures - 1) + Random.Shared.NextDouble());
                    break;
                case PaymentStatus.Pending:
                    job.Failures = 0;
                    job.NextRunAt = now;
                    break;
                case PaymentStatus.Captured:
                    var captured = new PaymentCapturedV1(Guid.CreateVersion7(), now, intent.Id.Value, intent.ReservationId,
                        intent.AmountMinor, intent.Currency);
                    job.CaptureMessageId = captured.MessageId;
                    job.NextRunAt = null;
                    db.Set<OutboxMessage>().Add(OutboxMessage.Create(captured.MessageId, PaymentCapturedV1.LogicalEventType,
                        PaymentCapturedV1.Version, now, intent.ReservationId, null, captured));
                    break;
                default:
                    job.NextRunAt = null;
                    break;
            }

            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    internal Task<DateTimeOffset> ClockAsync(CancellationToken token) =>
        db.Database.SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);

    internal Task<PaymentJob> LockJobAsync(PaymentId id, CancellationToken token) =>
        db.Jobs.FromSqlInterpolated($"SELECT * FROM payments.jobs WHERE payment_id = {id.Value} FOR UPDATE").SingleAsync(token);
}
