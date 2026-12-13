using CinemaTicket.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Payments.Application;
using Payments.Contracts;
using Payments.Domain;

namespace Payments.Infrastructure;

internal sealed class PaymentBookingResolution(PaymentsDbContext db, PaymentStore store) : IPaymentBookingResolution
{
    public Task<bool> IsRecordedCaptureAsync(PaymentCapturedV1 capture, CancellationToken token) =>
        (from intent in db.Intents
         join job in db.Jobs on intent.Id equals job.PaymentId
         where intent.Id == new PaymentId(capture.PaymentId) && intent.ReservationId == capture.ReservationId &&
               intent.AmountMinor == capture.AmountMinor && intent.Currency == capture.Currency &&
               intent.Status == PaymentStatus.Captured && job.CaptureMessageId == capture.MessageId
         select job.PaymentId).AnyAsync(token);

    public async Task RecordAsync(PaymentCapturedV1 capture, PaymentBookingDisposition disposition, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var job = await store.LockJobAsync(new PaymentId(capture.PaymentId), token);
            if (job.BookingDisposition != PaymentBookingDisposition.Pending)
            {
                if (job.BookingDisposition != disposition)
                    throw new InvalidOperationException("Booking returned inconsistent terminal outcomes for one payment.");
                return;
            }

            var now = await store.ClockAsync(token);
            job.BookingDisposition = disposition;
            db.BookingReceipts.Add(new BookingReceipt { MessageId = capture.MessageId, PaymentId = job.PaymentId, ProcessedAt = now });
            var resolved = new PaymentBookingResolvedV1(Guid.CreateVersion7(), now, capture.PaymentId, capture.ReservationId, disposition);
            db.Set<OutboxMessage>().Add(OutboxMessage.Create(resolved.MessageId, PaymentBookingResolvedV1.LogicalEventType,
                PaymentBookingResolvedV1.Version, now, capture.ReservationId, capture.MessageId, resolved));

            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
}
