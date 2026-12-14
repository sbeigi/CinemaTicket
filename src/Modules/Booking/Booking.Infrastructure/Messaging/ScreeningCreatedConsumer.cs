using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using Booking.Application;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Infrastructure.Messaging;
using MassTransit;
using Scheduling.Contracts;

namespace Booking.Infrastructure.Messaging;

public sealed class PermanentScreeningMessageException(string code) : Exception(code);

public sealed class ScreeningCreatedConsumer(ICommandDispatcher commands) : IConsumer<IntegrationEnvelope>
{
    private static readonly Meter Meter = new("CinemaTicket.Messaging.Booking");
    private static readonly Counter<long> Duplicates = Meter.CreateCounter<long>("inbox.duplicates");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("inbox.processing.duration", "ms");

    public async Task Consume(ConsumeContext<IntegrationEnvelope> context)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var message = ReadMessage(context);
            var result = await commands.DispatchAsync(new ProcessScreeningCreatedCommand(message), context.CancellationToken);
            if (result.IsFailure)
                throw new PermanentScreeningMessageException(result.Error!.Code);

            if (result.Value == ScreeningEventProcessingOutcome.Duplicate)
                Duplicates.Add(1);
        }
        finally
        {
            TelemetryGuard.Record(() => Duration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds));
        }
    }

    private static ScreeningCreatedV1 ReadMessage(ConsumeContext<IntegrationEnvelope> context)
    {
        var envelope = context.Message;
        if (envelope.EventType != ScreeningCreatedV1.LogicalEventType ||
            envelope.ContractVersion != ScreeningCreatedV1.Version)
            throw new PermanentScreeningMessageException("Booking.ScreeningEvent.UnsupportedContract");

        if (envelope.Payload.ValueKind != JsonValueKind.Object)
            throw new PermanentScreeningMessageException("Booking.ScreeningEvent.InvalidPayload");

        if (!HasString(envelope.Payload, "eventType", ScreeningCreatedV1.LogicalEventType) ||
            !HasString(envelope.Payload, "sourceModule", "Scheduling") ||
            !envelope.Payload.TryGetProperty("contractVersion", out var version) ||
            version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) ||
            number != ScreeningCreatedV1.Version)
            throw new PermanentScreeningMessageException("Booking.ScreeningEvent.MetadataMismatch");

        ScreeningCreatedV1? message;
        try
        {
            message = envelope.Payload.Deserialize<ScreeningCreatedV1>(JsonSerializerOptions.Web);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentNullException)
        {
            throw new PermanentScreeningMessageException("Booking.ScreeningEvent.InvalidPayload");
        }

        var causation = context.Headers.Get<string>("CausationId");
        if (message is null || message.MessageId != envelope.MessageId || context.MessageId != envelope.MessageId ||
            message.CorrelationId != envelope.CorrelationId || context.CorrelationId != envelope.CorrelationId ||
            message.CausationId != envelope.CausationId || causation != envelope.CausationId?.ToString("D") ||
            message.OccurredAtUtc != envelope.OccurredAtUtc)
            throw new PermanentScreeningMessageException("Booking.ScreeningEvent.MetadataMismatch");

        return message;
    }

    private static bool HasString(JsonElement payload, string property, string expected) =>
        payload.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String &&
        value.ValueEquals(expected);
}
