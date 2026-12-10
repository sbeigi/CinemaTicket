using System.Text.Json;
using Booking.Application;
using CinemaTicket.Application.Cqrs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Booking.Presentation;

public static class BookingEndpoints
{
    private const int MaximumBodyBytes = 16 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapBookingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/booking/screenings/{screeningId:guid}/inventory", async (Guid screeningId, ICommandDispatcher dispatcher, HttpContext context, CancellationToken token) =>
        {
            var result = await dispatcher.DispatchAsync(new InitializeInventoryCommand(screeningId), token);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblemResult(context);
        }).Produces<InventoryDto>().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        endpoints.MapGet("/api/v1/booking/screenings/{screeningId:guid}/availability", async (Guid screeningId, IQueryDispatcher dispatcher, HttpContext context, CancellationToken token) =>
        {
            var result = await dispatcher.DispatchAsync(new GetInventoryQuery(screeningId), token);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblemResult(context);
        }).Produces<InventoryDto>().ProducesProblem(StatusCodes.Status404NotFound);
        endpoints.MapPost("/api/v1/booking/screenings/{screeningId:guid}/reservations", async (Guid screeningId, ICommandDispatcher dispatcher, HttpContext context, CancellationToken token) =>
        {
            if (context.Request.ContentLength > MaximumBodyBytes)
                return BodyTooLargeProblem(context);

            var bytes = new byte[MaximumBodyBytes + 1];
            CreateReservationBody? body;
            try
            {
                var length = await context.Request.Body.ReadAtLeastAsync(bytes, bytes.Length, throwOnEndOfStream: false, cancellationToken: token);
                if (length > MaximumBodyBytes)
                    return BodyTooLargeProblem(context);
                body = JsonSerializer.Deserialize<CreateReservationBody>(bytes.AsSpan(0, length), JsonOptions);
            }
            catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
            {
                return BodyTooLargeProblem(context);
            }
            catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status400BadRequest)
            {
                return MalformedProblem(context);
            }
            catch (JsonException)
            {
                return MalformedProblem(context);
            }
            if (body is null) return MalformedProblem(context);
            var actorId = GetActorId(context);
            if (actorId is null) return HeaderProblem(context);
            var idempotencyValues = context.Request.Headers["Idempotency-Key"];
            // Preserve duplicate detection for CQRS validation even when values are empty or identical.
            var idempotencyKey = idempotencyValues.Count switch
            {
                0 => null,
                1 => idempotencyValues[0] ?? string.Empty,
                _ => ","
            };
            var command = new CreateReservationCommand(screeningId, actorId, idempotencyKey, body.SeatIds);
            var result = await dispatcher.DispatchAsync(command, token);
            return result.IsSuccess ? Results.Created($"/api/v1/booking/reservations/{result.Value.Id}", result.Value) : result.ToProblemResult(context);
        }).Accepts<CreateReservationBody>("application/json")
            .Produces<ReservationDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        endpoints.MapGet("/api/v1/booking/reservations/{reservationId:guid}", async (Guid reservationId, IQueryDispatcher dispatcher, HttpContext context, CancellationToken token) =>
        {
            var actorId = GetActorId(context);
            if (actorId is null) return HeaderProblem(context);
            var result = await dispatcher.DispatchAsync(new GetReservationQuery(reservationId, actorId), token);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblemResult(context);
        }).Produces<ReservationDto>().ProducesProblem(StatusCodes.Status404NotFound);
        return endpoints;
    }

    private static string? GetActorId(HttpContext context)
    {
        var values = context.Request.Headers["X-Actor-Id"];
        return values.Count == 1 ? values[0] : null;
    }

    private static IResult HeaderProblem(HttpContext context) => Results.Problem(statusCode: StatusCodes.Status400BadRequest,
        title: "Invalid actor header", detail: "Provide exactly one X-Actor-Id header containing 1 to 128 characters.", instance: context.Request.Path,
        extensions: new Dictionary<string, object?> { ["code"] = "Booking.ActorId.Invalid", ["traceId"] = context.TraceIdentifier });

    private static IResult MalformedProblem(HttpContext context) => Results.Problem(statusCode: StatusCodes.Status400BadRequest,
        title: "Malformed request body", detail: "The request body must be valid JSON with a seatIds array.", instance: context.Request.Path,
        extensions: new Dictionary<string, object?> { ["code"] = "Booking.RequestBody.Malformed", ["traceId"] = context.TraceIdentifier });

    private static IResult BodyTooLargeProblem(HttpContext context) => Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge,
        title: "Request body too large", detail: "The request body exceeds the allowed size.", instance: context.Request.Path,
        extensions: new Dictionary<string, object?> { ["code"] = "Booking.RequestBody.TooLarge", ["traceId"] = context.TraceIdentifier });

    public sealed record CreateReservationBody(IReadOnlyList<Guid>? SeatIds);
}
