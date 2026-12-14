using System.Diagnostics.Metrics;
using CinemaTicket.Infrastructure.Messaging;
using Xunit;

namespace CinemaTicket.UnitTests.Payments;

public sealed class TelemetryGuardTests
{
    [Fact]
    public void Measurement_failure_is_swallowed_without_changing_caller_flow()
    {
        var completed = false;

        TelemetryGuard.Record(() => throw new InvalidOperationException("collector failure"));
        completed = true;

        Assert.True(completed);
    }

    [Fact]
    public void Observable_callback_failure_returns_an_empty_measurement_set()
    {
        IEnumerable<Measurement<long>> Read() => throw new InvalidOperationException("collection failure");

        Assert.Empty(TelemetryGuard.Observe(Read));
    }
}
