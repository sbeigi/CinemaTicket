using CinemaTicket.Application.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Scheduling.Presentation;

public static class ResultHttpMapping
{
    public static IResult ToProblemResult(this Result result, HttpContext context) =>
        result.IsSuccess ? throw new InvalidOperationException("Successful results must be mapped explicitly by the endpoint.") : ToProblemResult(result.Error!, context);

    public static IResult ToProblemResult<T>(this Result<T> result, HttpContext context) =>
        result.IsSuccess ? throw new InvalidOperationException("Successful results must be mapped explicitly by the endpoint.") : ToProblemResult(result.Error!, context);

    public static IResult ToProblemResult(this Error error, HttpContext context)
    {
        var (status, title) = error.Type switch
        {
            ErrorType.Validation => (StatusCodes.Status400BadRequest, "Validation failed"),
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "Resource not found"),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflict"),
            ErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden"),
            ErrorType.BusinessRuleViolation => (StatusCodes.Status422UnprocessableEntity, "Business rule rejected the operation"),
            ErrorType.Unavailable => (StatusCodes.Status503ServiceUnavailable, "Service temporarily unavailable"),
            _ => (StatusCodes.Status500InternalServerError, "Operation failed")
        };

        var problem = error.Type == ErrorType.Validation && error.ValidationErrors.Count > 0
            ? new ValidationProblemDetails(error.ValidationErrors.GroupBy(item => item.Field).ToDictionary(group => group.Key, group => group.Select(item => item.Description).ToArray()))
            : new ProblemDetails();
        problem.Status = status;
        problem.Title = title;
        problem.Detail = error.Description;
        problem.Instance = context.Request.Path;
        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        if (error.ValidationErrors.Count > 0)
            problem.Extensions["validationCodes"] = error.ValidationErrors.GroupBy(item => item.Field)
                .ToDictionary(group => group.Key, group => group.Select(item => item.Code).ToArray());
        if (error.Type == ErrorType.Unauthorized) context.Response.Headers.WWWAuthenticate = "Bearer";
        return TypedResults.Problem(problem);
    }
}
