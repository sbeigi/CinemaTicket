using Catalog.Presentation;
using CinemaTicket.Application.Results;

internal static class ErrorHandlingTestEndpoints
{
    public static void MapErrorHandlingTestEndpoints(this WebApplication app)
    {
        app.MapGet("/__test/errors/not-found", (HttpContext context) => new Error("Catalog.Cinema.NotFound", "Cinema was not found.", ErrorType.NotFound).ToProblemResult(context));
        app.MapGet("/__test/errors/conflict", (HttpContext context) => new Error("Booking.Seat.AlreadyReserved", "Seat is already reserved.", ErrorType.Conflict).ToProblemResult(context));
        app.MapGet("/__test/errors/validation", (HttpContext context) => Error.Validation("Catalog.Cinema.InvalidName", "Name is invalid.", new ValidationFailure("name", "Catalog.Cinema.InvalidName", "Name is required.")).ToProblemResult(context));
        app.MapGet("/__test/errors/forbidden", (HttpContext context) => new Error("Catalog.Cinema.Forbidden", "Operation is forbidden.", ErrorType.Forbidden).ToProblemResult(context));
        app.MapGet("/__test/errors/unauthorized", (HttpContext context) => new Error("Catalog.Cinema.Unauthorized", "Authentication is required.", ErrorType.Unauthorized).ToProblemResult(context));
        app.MapGet("/__test/errors/business", (HttpContext context) => new Error("Catalog.Cinema.RuleRejected", "Operation violates a business rule.", ErrorType.BusinessRuleViolation).ToProblemResult(context));
        app.MapGet("/__test/errors/failure", (HttpContext context) => new Error("Catalog.Operation.Failed", "Unexpected operation failure.", ErrorType.Failure).ToProblemResult(context));
        app.MapGet("/__test/errors/throw", (Func<IResult>)(() => throw new InvalidOperationException("SENSITIVE test exception details")));
        app.MapGet("/__test/errors/client-cancel", async (HttpContext context) =>
        {
            CancellationProbe.Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
        });
    }
}

public static class CancellationProbe
{
    public static readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
}
