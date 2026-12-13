using Microsoft.EntityFrameworkCore;
using Payments.Domain;

namespace Payments.Infrastructure;

/// <summary>Trusted simulator notification intake. Notifications only wake reconciliation; they never decide a charge.</summary>
public interface IPaymentGatewayWebhookInbox
{
    Task<GatewayWebhookAcceptance> AcceptAsync(int gatewayIndex, Guid notificationId, Guid operationId,
        Guid attemptId, CancellationToken token);
}

public enum GatewayWebhookAcceptance { Accepted, Duplicate, Conflict, Ignored, Rejected }

internal sealed class PaymentGatewayWebhookInbox(PaymentsDbContext db) : IPaymentGatewayWebhookInbox
{
    public async Task<GatewayWebhookAcceptance> AcceptAsync(int gatewayIndex, Guid notificationId, Guid operationId,
        Guid attemptId, CancellationToken token)
    {
        try
        {
            if (gatewayIndex is < 0 or > 2 || notificationId == Guid.Empty || operationId == Guid.Empty || attemptId == Guid.Empty)
                return GatewayWebhookAcceptance.Rejected;

            var operationKey = new ProviderOperationId(operationId);
            var attemptKey = new PaymentAttemptId(attemptId);
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var attempt = await db.Attempts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == attemptKey, token);
            var hasOperation = await db.GatewayOperations.AsNoTracking().AnyAsync(x =>
                x.GatewayIndex == gatewayIndex && x.OperationId == operationKey, token);
            if (attempt is null || !hasOperation || attempt.GatewayIndex != gatewayIndex || attempt.OperationId != operationKey)
                return GatewayWebhookAcceptance.Rejected;

            var job = await db.Jobs.FromSqlInterpolated($"""
                SELECT * FROM payments.jobs WHERE payment_id = {attempt.PaymentId.Value} FOR UPDATE
                """).SingleOrDefaultAsync(token);
            if (job is null)
                throw new InvalidOperationException("The simulator notification has no durable payment job.");

            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO payments.simulator_webhook_inbox (gateway_index, notification_id, attempt_id)
                VALUES ({gatewayIndex}, {notificationId}, {attemptKey.Value})
                ON CONFLICT (gateway_index, notification_id) DO NOTHING
                """, token);
            if (inserted == 0)
            {
                var existingAttemptId = await db.Database.SqlQuery<Guid>($"""
                    SELECT attempt_id AS "Value" FROM payments.simulator_webhook_inbox
                    WHERE gateway_index = {gatewayIndex} AND notification_id = {notificationId}
                    """).SingleAsync(token);
                await transaction.CommitAsync(token);
                return existingAttemptId == attemptId
                    ? GatewayWebhookAcceptance.Duplicate
                    : GatewayWebhookAcceptance.Conflict;
            }

            var intent = await db.Intents.AsNoTracking().SingleAsync(x => x.Id == attempt.PaymentId, token);
            var isCurrent = intent.GatewayIndex == gatewayIndex && attempt.GatewayIndex == intent.GatewayIndex;
            var isNonterminal = intent.Status is PaymentStatus.Pending or PaymentStatus.Unknown;
            if (!isCurrent || !isNonterminal)
            {
                await transaction.CommitAsync(token);
                return GatewayWebhookAcceptance.Ignored;
            }

            if (job.LeaseOwner is null && job.LeaseUntil is null)
            {
                var now = await db.Database.SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);
                job.NextRunAt = now;
                await db.SaveChangesAsync(token);
            }

            await transaction.CommitAsync(token);
            return GatewayWebhookAcceptance.Accepted;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
}
