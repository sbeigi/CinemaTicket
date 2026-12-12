using System.Text.Json;
using MassTransit;

namespace CinemaTicket.Infrastructure.Messaging;

[MessageUrn("cinematicket:integration-envelope-v1")]
public sealed record IntegrationEnvelope(string EventType, int ContractVersion, Guid MessageId,
    DateTimeOffset OccurredAtUtc, Guid CorrelationId, Guid? CausationId, JsonElement Payload);

public sealed record OutboxRoute(string EventType, int ContractVersion, Uri Address);

public sealed class RabbitMqOutboxTransport(ISendEndpointProvider endpoints, IEnumerable<OutboxRoute> routes)
    : IOutboxTransport
{
    public async Task PublishAsync(OutboxClaim claim, CancellationToken token)
    {
        var route = routes.SingleOrDefault(route =>
            route.EventType == claim.EventType && route.ContractVersion == claim.ContractVersion);
        if (route is null)
            throw new OutboxPublishException(OutboxFailure.InvalidContract);

        JsonElement payload;
        try
        {
            payload = JsonSerializer.Deserialize<JsonElement>(claim.Payload);
        }
        catch (JsonException)
        {
            throw new OutboxPublishException(OutboxFailure.InvalidContract);
        }

        var message = new IntegrationEnvelope(claim.EventType, claim.ContractVersion, claim.MessageId,
            claim.OccurredAtUtc, claim.CorrelationId, claim.CausationId, payload);
        var endpoint = await endpoints.GetSendEndpoint(route.Address).WaitAsync(token);
        try
        {
            await endpoint.Send(message, context =>
            {
                context.MessageId = claim.MessageId;
                context.CorrelationId = claim.CorrelationId;
                context.Durable = true;
                if (claim.CausationId is { } causationId)
                    context.Headers.Set("CausationId", causationId.ToString("D"));
                context.GetPayload<RabbitMqSendContext>().Mandatory = true;
            }, token);
        }
        catch (Exception exception) when (exception is MessageReturnedException or RabbitMQ.Client.Exceptions.PublishException ||
            exception.InnerException is RabbitMQ.Client.Exceptions.PublishException)
        {
            throw new OutboxPublishException(OutboxFailure.Rejected);
        }
    }
}
