using System.Diagnostics.Metrics;

namespace CinemaTicket.Infrastructure.Messaging;

internal static class TelemetryGuard
{
    public static void Record(Action measurement)
    {
        try { measurement(); }
        catch (Exception) { /* Observability must not change durable work outcomes. */ }
    }

    public static IEnumerable<Measurement<T>> Observe<T>(Func<IEnumerable<Measurement<T>>> callback) where T : struct
    {
        try { return callback().ToArray(); }
        catch (Exception) { return []; }
    }
}
