using CinemaTicket.SharedKernel.Domain;
using Xunit;

namespace CinemaTicket.UnitTests.SharedKernel;

public sealed class AggregateRootTests
{
    [Fact]
    public void Valid_transition_registers_event_but_rejected_transition_does_not()
    {
        var aggregate = new SampleAggregate();
        Assert.Throws<InvalidOperationException>(() => aggregate.Activate(DateTimeOffset.UnixEpoch));
        Assert.Empty(aggregate.PendingEvents);
        aggregate.Prepare();
        aggregate.Activate(DateTimeOffset.UnixEpoch);
        Assert.Single(aggregate.PendingEvents);
        Assert.Equal(DateTimeOffset.UnixEpoch, aggregate.PendingEvents.Single().OccurredAtUtc);
    }

    [Fact]
    public void Events_keep_order_and_expose_no_mutation_surface()
    {
        var aggregate = new SampleAggregate(); aggregate.Prepare();
        aggregate.Activate(DateTimeOffset.UnixEpoch); aggregate.Record(DateTimeOffset.UnixEpoch.AddSeconds(1));
        Assert.Equal(new[] { DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddSeconds(1) }, aggregate.PendingEvents.Select(e => e.OccurredAtUtc));
        var exposed = Assert.IsAssignableFrom<IList<IDomainEvent>>(aggregate.PendingEvents);
        Assert.Throws<NotSupportedException>(() => exposed.Clear());
        aggregate.ClearProcessedEvents(); Assert.Empty(aggregate.PendingEvents);
    }

    private sealed class SampleAggregate : AggregateRoot<Guid>
    {
        private bool _prepared;
        public void Prepare() => _prepared = true;
        public void Activate(DateTimeOffset now)
        {
            if (!_prepared) throw new InvalidOperationException("Not prepared.");
            RegisterDomainEvent(new SampleEvent(now)); _prepared = false;
        }
        public void Record(DateTimeOffset now) => RegisterDomainEvent(new SampleEvent(now));
    }
    private sealed record SampleEvent(DateTimeOffset OccurredAtUtc) : IDomainEvent;
}
