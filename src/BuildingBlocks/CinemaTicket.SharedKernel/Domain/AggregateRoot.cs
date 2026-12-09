using System.Collections.ObjectModel;

namespace CinemaTicket.SharedKernel.Domain;

public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
    private readonly List<IDomainEvent> _pendingEvents = [];
    private readonly ReadOnlyCollection<IDomainEvent> _eventsView;

    protected AggregateRoot() => _eventsView = _pendingEvents.AsReadOnly();
    protected AggregateRoot(TId id) : base(id) => _eventsView = _pendingEvents.AsReadOnly();

    public IReadOnlyCollection<IDomainEvent> PendingEvents => _eventsView;
    protected void RegisterDomainEvent(IDomainEvent domainEvent) => _pendingEvents.Add(domainEvent ?? throw new ArgumentNullException(nameof(domainEvent)));
    public void ClearProcessedEvents() => _pendingEvents.Clear();
}
