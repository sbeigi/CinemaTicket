using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Infrastructure.Messaging;
using MassTransit;
using Payments.Application;
using Payments.Contracts;

namespace Payments.Infrastructure;

public sealed class InvalidPaymentCaptureException(string code) : Exception(code);

public sealed class PaymentCapturedConsumer(ICommandDispatcher dispatcher) : IConsumer<IntegrationEnvelope>
{
    private static readonly Meter Meter = new("CinemaTicket.Messaging.Payments");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("consumer.processing.duration", "ms");

    public async Task Consume(ConsumeContext<IntegrationEnvelope> context)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var envelope = context.Message;
            if (envelope.EventType != PaymentCapturedV1.LogicalEventType || envelope.ContractVersion != PaymentCapturedV1.Version)
                throw new InvalidPaymentCaptureException("Payments.Capture.UnsupportedContract");

            PaymentCapturedV1? capture;
            try
            {
                capture = envelope.Payload.Deserialize<PaymentCapturedV1>(JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                throw new InvalidPaymentCaptureException("Payments.Capture.InvalidPayload");
            }

            if (capture is null || capture.PaymentId == Guid.Empty || capture.ReservationId == Guid.Empty ||
                capture.MessageId == Guid.Empty || capture.MessageId != envelope.MessageId || capture.MessageId != context.MessageId ||
                capture.ReservationId != envelope.CorrelationId || capture.ReservationId != context.CorrelationId ||
                capture.OccurredAtUtc != envelope.OccurredAtUtc || envelope.CausationId is not null)
                throw new InvalidPaymentCaptureException("Payments.Capture.MetadataMismatch");

            var result = await dispatcher.DispatchAsync(new ResolveCapturedPayment(capture), context.CancellationToken);
            if (result.IsFailure)
                throw new InvalidPaymentCaptureException(result.Error!.Code);
        }
        finally
        {
            TelemetryGuard.Record(() => Duration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds));
        }
    }
}
