using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

internal sealed class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (context.Response.HasStarted) return false;

        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        LogUnexpected(logger, context, exception);
        if (context.RequestAborted.IsCancellationRequested) return true;
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Type = "about:blank",
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = traceId;
        var written = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem,
            Exception = exception
        });
        if (!written)
        {
            context.Response.ContentType = null;
            context.Response.ContentLength = 0;
        }
        return true;
    }

    internal static void LogUnexpected(ILogger logger, HttpContext context, Exception exception) =>
        logger.LogError(exception, "Unhandled request exception. TraceId: {TraceId}; Method: {Method}; Path: {Path}",
            Activity.Current?.Id ?? context.TraceIdentifier, context.Request.Method, context.Request.Path);
}
