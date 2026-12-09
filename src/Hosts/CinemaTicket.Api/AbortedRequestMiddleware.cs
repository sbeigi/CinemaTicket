internal sealed class AbortedRequestMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandler> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (context.RequestAborted.IsCancellationRequested)
        {
            // Handle this before UseExceptionHandler's broader aborted-request classification.
            if (exception is OperationCanceledException canceled && canceled.CancellationToken == context.RequestAborted)
                logger.LogDebug("Request aborted by client. TraceId: {TraceId}", context.TraceIdentifier);
            else
                GlobalExceptionHandler.LogUnexpected(logger, context, exception);

            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
    }
}
