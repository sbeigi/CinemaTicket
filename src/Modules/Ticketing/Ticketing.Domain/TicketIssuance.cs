namespace Ticketing.Domain;

public sealed class TicketIssuance
{
    public Guid OperationId { get; }
    public Guid ReservationId { get; }
    public Guid PaymentId { get; }
    public DateTimeOffset IssuedAtUtc { get; }
    public IReadOnlyList<IssuedTicket> Tickets { get; }

    private TicketIssuance(Guid operationId, Guid reservationId, Guid paymentId,
        DateTimeOffset issuedAtUtc, IReadOnlyList<IssuedTicket> tickets)
    {
        OperationId = operationId;
        ReservationId = reservationId;
        PaymentId = paymentId;
        IssuedAtUtc = issuedAtUtc;
        Tickets = tickets;
    }

    public static TicketIssuance Create(Guid operationId, Guid reservationId, Guid paymentId,
        IReadOnlyList<Guid> seatIds, DateTimeOffset issuedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(seatIds);
        if (operationId == Guid.Empty || reservationId == Guid.Empty || paymentId == Guid.Empty)
            throw new ArgumentException("Issuance identities are required.");
        if (seatIds.Count is < 1 or > 20 || seatIds.Any(id => id == Guid.Empty) || seatIds.Distinct().Count() != seatIds.Count)
            throw new ArgumentException("An issuance requires distinct seat identities.", nameof(seatIds));
        if (issuedAtUtc.Offset != TimeSpan.Zero) throw new ArgumentException("Issuance time must be UTC.", nameof(issuedAtUtc));
        return new TicketIssuance(operationId, reservationId, paymentId, issuedAtUtc,
            Array.AsReadOnly(seatIds.Order().Select(seatId => new IssuedTicket(Guid.CreateVersion7(), seatId)).ToArray()));
    }
}

public sealed record IssuedTicket(Guid TicketId, Guid SeatId);
