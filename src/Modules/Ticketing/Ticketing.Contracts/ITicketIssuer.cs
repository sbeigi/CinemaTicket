namespace Ticketing.Contracts;

public enum TicketIssuanceOutcome
{
    Issued = 0,
    Rejected = 1,
    AlreadyIssued = 2,
    Conflict = 3
}

public interface ITicketIssuer
{
    Task<TicketIssuanceOutcome> IssueAsync(Guid operationId, Guid reservationId, Guid paymentId, CancellationToken token);
}
