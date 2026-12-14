using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using System.Text.Json;
using Booking.Contracts;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Infrastructure.Messaging;
using Fulfillment.Application;
using Fulfillment.Domain;
using MassTransit;
using Payments.Contracts;

namespace Fulfillment.Infrastructure;

public sealed class InvalidFulfillmentSignalException(string code) : Exception(code);

public sealed class FulfillmentConsumer(ICommandDispatcher dispatcher) : IConsumer<IntegrationEnvelope>
{
    private static readonly Meter Meter = new("CinemaTicket.Messaging.Fulfillment");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("consumer.processing.duration", "ms");

    public async Task Consume(ConsumeContext<IntegrationEnvelope> context)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var envelope = context.Message;
            if (envelope.ContractVersion != 1 || envelope.MessageId == Guid.Empty ||
                context.MessageId != envelope.MessageId || context.CorrelationId != envelope.CorrelationId ||
                context.Headers.Get<string>("CausationId") != envelope.CausationId?.ToString("D") ||
                envelope.Payload.ValueKind != JsonValueKind.Object)
                throw Invalid();

            var fact = Parse(envelope);
            if (fact.Reservation == Guid.Empty || fact.Reservation != envelope.CorrelationId ||
                fact.Message != envelope.MessageId || fact.OccurredAt != envelope.OccurredAtUtc || fact.Payment == Guid.Empty)
                throw Invalid();

            var canonical = JsonSerializer.SerializeToUtf8Bytes(new
            {
                envelope.EventType, envelope.ContractVersion, envelope.CausationId, fact.Payload
            }, JsonSerializerOptions.Web);
            var result = await dispatcher.DispatchAsync(
                new ObserveFulfillmentSignal(fact.Message, fact.Reservation, fact.Payment, fact.Kind, SHA256.HashData(canonical)),
                context.CancellationToken);
            if (result.IsFailure)
                throw new InvalidFulfillmentSignalException(result.Error!.Code);
        }
        finally
        {
            TelemetryGuard.Record(() => Duration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds));
        }
    }

    private static Fact Parse(IntegrationEnvelope envelope)
    {
        try
        {
            return envelope.EventType switch
            {
                ReservationCreatedV1.LogicalEventType => Held(Read<ReservationCreatedV1>(envelope)),
                ReservationExpiredV1.LogicalEventType => Expired(Read<ReservationExpiredV1>(envelope)),
                PaymentCapturedV1.LogicalEventType => Captured(Read<PaymentCapturedV1>(envelope)),
                PaymentBookingResolvedV1.LogicalEventType => Resolved(Read<PaymentBookingResolvedV1>(envelope)),
                _ => throw new InvalidFulfillmentSignalException("Fulfillment.Signal.UnsupportedContract")
            };
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw Invalid();
        }
    }

    private static T Read<T>(IntegrationEnvelope envelope) where T : class =>
        envelope.Payload.Deserialize<T>(JsonSerializerOptions.Web) ?? throw Invalid();

    private static Fact Held(ReservationCreatedV1 message) => new(message.MessageId, message.ReservationId, null,
        message.OccurredAtUtc, FulfillmentSignalKind.ReservationHeld, message);

    private static Fact Expired(ReservationExpiredV1 message) => new(message.MessageId, message.ReservationId, null,
        message.OccurredAtUtc, FulfillmentSignalKind.ReservationExpired, message);

    private static Fact Captured(PaymentCapturedV1 message) => new(message.MessageId, message.ReservationId, message.PaymentId,
        message.OccurredAtUtc, FulfillmentSignalKind.PaymentCaptured, message);

    private static Fact Resolved(PaymentBookingResolvedV1 message)
    {
        var kind = message.Disposition switch
        {
            PaymentBookingDisposition.Confirmed => FulfillmentSignalKind.BookingConfirmed,
            PaymentBookingDisposition.Late or PaymentBookingDisposition.Conflicting or PaymentBookingDisposition.Rejected
                => FulfillmentSignalKind.BookingRejected,
            _ => throw Invalid()
        };
        return new Fact(message.MessageId, message.ReservationId, message.PaymentId, message.OccurredAtUtc, kind, message);
    }

    private static InvalidFulfillmentSignalException Invalid() => new("Fulfillment.Signal.InvalidEnvelope");

    private sealed record Fact(Guid Message, Guid Reservation, Guid? Payment, DateTimeOffset OccurredAt,
        FulfillmentSignalKind Kind, object Payload);
}
