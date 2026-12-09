using Catalog.Presentation;
using CinemaTicket.Application.Cqrs;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using CinemaTicket.Application.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CinemaTicket.IntegrationTests;

internal static class ErrorHandlingTestEndpoints
{
    public static void MapErrorHandlingTestEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/__test/errors/not-found", (HttpContext context) => new Error("Catalog.Cinema.NotFound", "Cinema was not found.", ErrorType.NotFound).ToProblemResult(context));
        app.MapGet("/__test/errors/conflict", (HttpContext context) => new Error("Booking.Seat.AlreadyReserved", "Seat is already reserved.", ErrorType.Conflict).ToProblemResult(context));
        app.MapGet("/__test/errors/validation", (HttpContext context) => Error.Validation("Catalog.Cinema.InvalidName", "Name is invalid.", new ValidationFailure("name", "Catalog.Cinema.InvalidName", "Name is required.")).ToProblemResult(context));
        app.MapGet("/__test/errors/forbidden", (HttpContext context) => new Error("Catalog.Cinema.Forbidden", "Operation is forbidden.", ErrorType.Forbidden).ToProblemResult(context));
        app.MapGet("/__test/errors/unauthorized", (HttpContext context) => new Error("Catalog.Cinema.Unauthorized", "Authentication is required.", ErrorType.Unauthorized).ToProblemResult(context));
        app.MapGet("/__test/errors/business", (HttpContext context) => new Error("Catalog.Cinema.RuleRejected", "Operation violates a business rule.", ErrorType.BusinessRuleViolation).ToProblemResult(context));
        app.MapGet("/__test/errors/failure", (HttpContext context) => new Error("Catalog.Operation.Failed", "Unexpected operation failure.", ErrorType.Failure).ToProblemResult(context));
        app.MapGet("/__test/errors/throw", (Func<IResult>)(() => throw new InvalidOperationException("SENSITIVE test exception details")));
        app.MapGet("/__test/errors/validated-command", async (HttpContext context, ICommandDispatcher dispatcher) =>
        {
            var result = await dispatcher.DispatchAsync(new ValidationCommand(""), context.RequestAborted);
            return result.IsSuccess ? TypedResults.Ok() : result.ToProblemResult(context);
        });
        app.MapGet("/__test/errors/unexpected-cancellation", (Func<IResult>)(() => throw new OperationCanceledException("Unrelated cancellation")));
        app.MapGet("/__test/errors/aborted-fault/{kind}", (HttpContext context, string kind) =>
        {
            context.RequestAborted = new CancellationToken(canceled: true);
            if (kind == "foreign-token")
                throw new OperationCanceledException("Cancellation with unrelated token");
            throw new IOException("Unrelated transport failure");
        });
        app.MapGet("/__test/errors/started", async (HttpContext context) =>
        {
            context.Response.StatusCode = StatusCodes.Status202Accepted;
            context.Response.ContentType = "text/plain";
            await context.Response.WriteAsync("started");
            await context.Response.Body.FlushAsync();
            await context.RequestServices.GetRequiredService<RequestProbe>().FailStartedResponse.Task
                .WaitAsync(context.RequestAborted);
            throw new InvalidOperationException("Started response failure");
        });
        app.MapGet("/__test/errors/client-cancel", async (HttpContext context) =>
        {
            context.RequestServices.GetRequiredService<RequestProbe>().Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
        });
    }
}

internal sealed class RequestProbe
{
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource FailStartedResponse { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int HandlerCalls;
}

internal sealed record ValidationCommand(string Name) : ICommand;

internal sealed class ValidationCommandHandler(RequestProbe probe) : ICommandHandler<ValidationCommand>
{
    public Task<Result> HandleAsync(ValidationCommand command, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref probe.HandlerCalls);
        return Task.FromResult(Result.Success());
    }
}

internal sealed class ModelRules : AbstractValidator<ValidationCommand>
{
    public ModelRules() => RuleFor(command => command).Must(_ => false).WithMessage("Invalid combination.");
}

internal sealed class FieldRules : AbstractValidator<ValidationCommand>
{
    public FieldRules()
    {
        RuleFor(command => command.Name).NotEmpty().WithErrorCode("Test.Name.Required").WithMessage("Name is required.");
        RuleFor(command => command.Name).Must(_ => false).WithErrorCode("legacy-name").WithMessage("Name is disallowed.");
    }
}
