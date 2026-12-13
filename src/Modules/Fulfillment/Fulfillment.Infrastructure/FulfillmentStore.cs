using CinemaTicket.Application.Results;
using Fulfillment.Application;
using Fulfillment.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fulfillment.Infrastructure;

internal sealed class FulfillmentStore(FulfillmentDbContext db) : IFulfillmentStore
{
    public async Task<Result<bool>> ObserveAsync(ObserveFulfillmentSignal signal, CancellationToken token)
    {
        if (signal.MessageId == Guid.Empty || signal.ReservationId == Guid.Empty || signal.Fingerprint is not { Length: 32 })
            return Conflict("Fulfillment.Signal.Invalid", "Invalid fulfillment signal identity.");

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var recorded = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO fulfillment.inbox (message_id, fingerprint, processed_at)
                VALUES ({signal.MessageId}, {signal.Fingerprint}, clock_timestamp())
                ON CONFLICT (message_id) DO NOTHING
                """, token);
            if (recorded == 0)
            {
                var original = await db.Database.SqlQuery<byte[]>($"""
                    SELECT fingerprint AS "Value" FROM fulfillment.inbox WHERE message_id = {signal.MessageId}
                    """).SingleAsync(token);
                return original.AsSpan().SequenceEqual(signal.Fingerprint)
                    ? Result<bool>.Success(false)
                    : Conflict("Fulfillment.Signal.IdentityConflict", "This signal identity has a different payload.");
            }

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO fulfillment.processes (reservation_id, state) VALUES ({signal.ReservationId}, 0)
                ON CONFLICT (reservation_id) DO NOTHING
                """, token);
            var process = await db.Processes.FromSqlInterpolated($"""
                SELECT * FROM fulfillment.processes WHERE reservation_id = {signal.ReservationId} FOR UPDATE
                """).SingleAsync(token);
            var previousEffect = process.Effect;
            if (!process.Observe(signal.Kind, signal.PaymentId, Guid.CreateVersion7()))
            {
                await transaction.RollbackAsync(token);
                return Conflict("Fulfillment.Process.ConflictingFact", "This signal is incompatible with the existing workflow.");
            }
            if (!previousEffect.HasValue && process.Effect.HasValue)
                db.Jobs.Add(new FulfillmentJob { Id = process.Id, DueAt = await ClockAsync(token) });

            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Result<bool>.Success(true);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_fulfillment_payment" })
        {
            return Conflict("Fulfillment.Payment.ConflictingReservation", "This payment belongs to another workflow.");
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    public async Task<FulfillmentClaim?> ClaimAsync(Guid owner, TimeSpan lease, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var candidates = await db.Jobs.FromSqlRaw("""
                SELECT * FROM fulfillment.jobs
                WHERE due_at <= clock_timestamp() AND (lease_until IS NULL OR lease_until <= clock_timestamp())
                ORDER BY due_at, reservation_id LIMIT 1 FOR UPDATE SKIP LOCKED
                """).ToListAsync(token);
            var job = candidates.SingleOrDefault();
            if (job is null)
                return null;

            var process = await db.Processes.AsNoTracking().SingleAsync(x => x.Id == job.Id, token);
            job.LeaseOwner = owner;
            job.LeaseUntil = await ClockAsync(token) + lease;
            job.Fence++;
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return new FulfillmentClaim(process.Id.Value, process.PaymentId!.Value, process.OperationId!.Value,
                process.Effect!.Value, owner, job.Fence);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    public async Task FinishAsync(FulfillmentClaim claim, FulfillmentWorkOutcome outcome, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var job = await db.Jobs.FromSqlInterpolated($"""
                SELECT * FROM fulfillment.jobs WHERE reservation_id = {claim.ReservationId} FOR UPDATE
                """).SingleAsync(token);
            var now = await ClockAsync(token);
            if (job.LeaseOwner != claim.Owner || job.Fence != claim.Fence || job.LeaseUntil <= now)
                return;

            var process = await db.Processes.SingleAsync(x => x.Id == job.Id, token);
            process.Finish(outcome);
            job.LeaseOwner = null;
            job.LeaseUntil = null;
            job.DueAt = null;
            if (outcome == FulfillmentWorkOutcome.Retry)
            {
                job.Retries = Math.Min(job.Retries + 1, 7);
                job.DueAt = now + TimeSpan.FromSeconds(Math.Pow(2, job.Retries - 1) + Random.Shared.NextDouble());
            }

            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private Task<DateTimeOffset> ClockAsync(CancellationToken token) =>
        db.Database.SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);

    private static Result<bool> Conflict(string code, string message) =>
        Result<bool>.Failure(new Error(code, message, ErrorType.Conflict));
}
