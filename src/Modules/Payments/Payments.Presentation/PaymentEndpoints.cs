using CinemaTicket.Application.Cqrs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Payments.Application;

namespace Payments.Presentation;

public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/payments");
        group.MapPost("/reservations/{reservationId:guid}", async (Guid reservationId, PaymentBody body,
            ICommandDispatcher dispatcher, HttpContext context, CancellationToken token) =>
        {
            var result = await dispatcher.DispatchAsync(
                new InitiatePayment(reservationId, ReadActor(context), body.AmountMinor, body.Currency), token);
            return result.IsSuccess
                ? Results.Accepted($"/api/v1/payments/{result.Value.Id}", result.Value)
                : result.ToProblemResult(context);
        }).Produces<PaymentDto>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{paymentId:guid}", async (Guid paymentId, IQueryDispatcher dispatcher, HttpContext context, CancellationToken token) =>
        {
            var result = await dispatcher.DispatchAsync(new GetPayment(paymentId, ReadActor(context)), token);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblemResult(context);
        }).Produces<PaymentDto>().ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static string ReadActor(HttpContext context)
    {
        var values = context.Request.Headers["X-Actor-Id"];
        return values.Count == 1 ? values[0] ?? string.Empty : string.Empty;
    }

    public sealed record PaymentBody(long AmountMinor, string Currency);
}
