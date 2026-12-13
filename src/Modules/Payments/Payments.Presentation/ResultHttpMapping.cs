using CinemaTicket.Application.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Payments.Presentation;

internal static class ResultHttpMapping
{
    public static IResult ToProblemResult(this Result result, HttpContext context) => ToProblemResult(result.Error!, context);
    public static IResult ToProblemResult<T>(this Result<T> result, HttpContext context) => ToProblemResult(result.Error!, context);

    private static IResult ToProblemResult(Error error, HttpContext context)
    {
        var (status, title) = error.Type switch
        {
            ErrorType.Validation => (400, "Validation failed"), ErrorType.NotFound => (404, "Resource not found"),
            ErrorType.Conflict => (409, "Conflict"), ErrorType.Unauthorized => (401, "Unauthorized"),
            ErrorType.Forbidden => (403, "Forbidden"), ErrorType.BusinessRuleViolation => (422, "Operation rejected"),
            ErrorType.Unavailable => (503, "Operation unavailable"), _ => (500, "Operation failed")
        };
        var problem = error.Type == ErrorType.Validation && error.ValidationErrors.Count > 0
            ? new ValidationProblemDetails(error.ValidationErrors.GroupBy(x => x.Field).ToDictionary(g => g.Key, g => g.Select(x => x.Description).ToArray()))
            : new ProblemDetails();
        problem.Status = status;
        problem.Title = title;
        problem.Detail = error.Description;
        problem.Instance = context.Request.Path;
        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        if (error.ValidationErrors.Count > 0)
            problem.Extensions["validationCodes"] = error.ValidationErrors.GroupBy(x => x.Field).ToDictionary(g => g.Key, g => g.Select(x => x.Code).ToArray());
        return TypedResults.Problem(problem);
    }
}
