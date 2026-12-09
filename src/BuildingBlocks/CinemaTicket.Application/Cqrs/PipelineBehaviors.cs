using System.Diagnostics;
using System.Text.RegularExpressions;
using CinemaTicket.Application.Results;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace CinemaTicket.Application.Cqrs;

internal sealed class OperationLoggingBehavior<TRequest, TResponse>(ILogger<OperationLoggingBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull where TResponse : IResult<TResponse>
{
    public async Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        logger.LogDebug("Starting application operation {OperationType}", typeof(TRequest).Name);
        var result = await next().ConfigureAwait(false);
        if (result.IsSuccess)
            logger.LogInformation("Application operation {OperationType} completed successfully", typeof(TRequest).Name);
        else
            logger.LogInformation("Application operation {OperationType} was rejected with {ErrorCode}", typeof(TRequest).Name, result.Error!.Code);
        return result;
    }
}

internal sealed class PerformanceBehavior<TRequest, TResponse>(ILogger<PerformanceBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull where TResponse : IResult<TResponse>
{
    private static readonly TimeSpan SlowOperationThreshold = TimeSpan.FromSeconds(1);

    public async Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var response = await next().ConfigureAwait(false);
        var elapsed = Stopwatch.GetElapsedTime(started);
        if (elapsed >= SlowOperationThreshold)
            logger.LogWarning("Application operation {OperationType} took {ElapsedMilliseconds} ms", typeof(TRequest).Name, elapsed.TotalMilliseconds);
        else
            logger.LogDebug("Application operation {OperationType} took {ElapsedMilliseconds} ms", typeof(TRequest).Name, elapsed.TotalMilliseconds);
        return response;
    }
}

internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull where TResponse : IResult<TResponse>
{
    private static readonly Regex StableCodePattern = new("^[A-Za-z0-9]+(?:\\.[A-Za-z0-9]+)+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();
        foreach (var validator in validators)
        {
            var validation = await validator.ValidateAsync(new ValidationContext<TRequest>(request), cancellationToken).ConfigureAwait(false);
            failures.AddRange(validation.Errors.Select(failure => new ValidationFailure(
                failure.PropertyName,
                StableCodePattern.IsMatch(failure.ErrorCode) ? failure.ErrorCode : "Application.Validation.Invalid",
                failure.ErrorMessage)));
        }

        if (failures.Count == 0) return await next().ConfigureAwait(false);
        var error = Error.Validation("Application.Request.ValidationFailed", "One or more validation errors occurred.", failures.ToArray());
        return TResponse.Failure(error);
    }
}
