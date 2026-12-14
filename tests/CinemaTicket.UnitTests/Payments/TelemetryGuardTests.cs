using System.Diagnostics.Metrics;
using CinemaTicket.Infrastructure.Messaging;
using Xunit;

namespace CinemaTicket.UnitTests.Payments;

public sealed class TelemetryGuardTests
{
    [Fact]
    public async Task Backlog_query_failure_does_not_prevent_worker_progression()
    {
        var progressed = false;
        Task<long> Read(CancellationToken _) => throw new InvalidOperationException("query failure");

        await TelemetryGuard.ReadBacklogAsync(Read, _ => { }, CancellationToken.None);
        progressed = true;

        Assert.True(progressed);
    }

    [Fact]
    public async Task Backlog_query_preserves_shutdown_cancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Task<long> Read(CancellationToken token) => Task.FromCanceled<long>(token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            TelemetryGuard.ReadBacklogAsync(Read, _ => { }, cancellation.Token));
    }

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
