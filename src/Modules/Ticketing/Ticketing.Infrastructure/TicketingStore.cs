using System.Data;
using Microsoft.EntityFrameworkCore;
using Ticketing.Application;
using Ticketing.Contracts;
using Ticketing.Domain;

namespace Ticketing.Infrastructure;

internal sealed class TicketingStore(TicketingDbContext db) : ITicketIssuanceStore
{
    public async Task<TicketIssuanceOutcome> IssueAsync(Guid operationId, Guid reservationId, Guid paymentId,
        IReadOnlyList<Guid> seatIds, CancellationToken token)
    {
        var issuance = TicketIssuance.Create(operationId, reservationId, paymentId, seatIds, DateTimeOffset.UtcNow);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO ticketing.ticket_issuances (operation_id, reservation_id, payment_id, issued_at_utc)
                VALUES ({issuance.OperationId}, {issuance.ReservationId}, {issuance.PaymentId}, {issuance.IssuedAtUtc})
                ON CONFLICT DO NOTHING
                """, token);
            if (inserted == 1)
            {
                db.Tickets.AddRange(issuance.Tickets.Select(ticket => new TicketRow
                {
                    TicketId = ticket.TicketId,
                    OperationId = issuance.OperationId,
                    SeatId = ticket.SeatId
                }));
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
                return TicketIssuanceOutcome.Issued;
            }

            var existing = await db.Issuances.AsNoTracking()
                .Where(x => x.OperationId == operationId || x.ReservationId == reservationId || x.PaymentId == paymentId)
                .ToListAsync(token);
            var matching = existing.SingleOrDefault(x => x.OperationId == operationId);
            var isReplay = matching is not null && matching.ReservationId == reservationId && matching.PaymentId == paymentId &&
                existing.Count == 1;
            if (isReplay)
            {
                var persistedSeats = await db.Tickets.AsNoTracking().Where(x => x.OperationId == operationId)
                    .OrderBy(x => x.SeatId).Select(x => x.SeatId).ToArrayAsync(token);
                isReplay = persistedSeats.SequenceEqual(seatIds.Order());
            }
            await transaction.CommitAsync(token);
            return isReplay ? TicketIssuanceOutcome.AlreadyIssued : TicketIssuanceOutcome.Conflict;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
}
