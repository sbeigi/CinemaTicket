using CinemaTicket.Application.Cqrs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Scheduling.Application;
namespace Scheduling.Presentation;
public static class Endpoints
{
    public static IEndpointRouteBuilder MapSchedulingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/scheduling/screenings", async (CreateScreeningCommand command, ICommandDispatcher dispatcher, HttpContext context, CancellationToken token) => {
            var result = await dispatcher.DispatchAsync(command, token);
            return result.IsSuccess ? Results.Created($"/api/v1/scheduling/screenings/{result.Value.Id}", result.Value) : result.ToProblemResult(context);
        });
        endpoints.MapGet("/api/v1/scheduling/screenings/{id:guid}", async (Guid id, IQueryDispatcher dispatcher, HttpContext context, CancellationToken token) => {
            var result = await dispatcher.DispatchAsync(new GetScreeningQuery(id), token);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblemResult(context);
        });
        return endpoints;
    }
}
