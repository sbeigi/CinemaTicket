namespace CinemaTicket.SharedKernel.Domain;

public interface IDomainEvent
{
    DateTimeOffset OccurredAtUtc { get; }
}
