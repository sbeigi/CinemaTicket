using Payments.Domain;
using Payments.Infrastructure;
using Xunit;

namespace CinemaTicket.UnitTests.Payments;

public sealed class GatewayCircuitRegistryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    private static readonly PaymentReconciliationSettings Settings = new(10, TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5), 2, TimeSpan.FromSeconds(10));

    [Fact]
    public void Open_circuit_rejects_calls_until_cooldown_expires()
    {
        var circuit = OpenCircuit();

        Assert.False(circuit.TryEnter(0, Now.AddSeconds(9)));
        Assert.True(circuit.TryEnter(0, Now.AddSeconds(10)));
    }

    [Fact]
    public async Task Half_open_circuit_admits_only_one_concurrent_probe()
    {
        var circuit = OpenCircuit();
        var admitted = new System.Collections.Concurrent.ConcurrentBag<bool>();

        await Task.WhenAll(Enumerable.Range(0, 64).Select(_ => Task.Run(() =>
            admitted.Add(circuit.TryEnter(0, Now.AddSeconds(10))))));

        Assert.Single(admitted, x => x);
    }

    [Theory]
    [InlineData(GatewayDecision.Captured, true)]
    [InlineData(GatewayDecision.Unknown, false)]
    public void Half_open_probe_success_resets_and_failure_reopens(GatewayDecision decision, bool shouldStayClosed)
    {
        var circuit = OpenCircuit();
        Assert.True(circuit.TryEnter(0, Now.AddSeconds(10)));
        circuit.Record(0, decision, Now.AddSeconds(10), Settings);

        Assert.Equal(shouldStayClosed, circuit.TryEnter(0, Now.AddSeconds(10)));
        if (shouldStayClosed)
        {
            circuit.Record(0, GatewayDecision.Unknown, Now.AddSeconds(11), Settings);
            Assert.True(circuit.TryEnter(0, Now.AddSeconds(11)));
        }
    }

    [Fact]
    public void Abandoned_half_open_probe_can_be_retried_after_shutdown_cancellation()
    {
        var circuit = OpenCircuit();
        Assert.True(circuit.TryEnter(0, Now.AddSeconds(10)));

        circuit.AbandonProbe(0);

        Assert.True(circuit.TryEnter(0, Now.AddSeconds(10)));
    }

    private static GatewayCircuitRegistry OpenCircuit()
    {
        var circuit = new GatewayCircuitRegistry();
        circuit.Record(0, GatewayDecision.Unknown, Now, Settings);
        circuit.Record(0, GatewayDecision.Unknown, Now, Settings);
        return circuit;
    }
}
