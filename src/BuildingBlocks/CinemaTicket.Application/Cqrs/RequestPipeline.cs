using CinemaTicket.Application.Results;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaTicket.Application.Cqrs;

internal sealed class RequestPipeline(IServiceProvider scopedServices)
{
    public Task<TResponse> ExecuteAsync<TRequest, TResponse, THandler>(TRequest request,
        Func<THandler, TRequest, CancellationToken, Task<TResponse>> invoke, CancellationToken cancellationToken)
        where TRequest : notnull where TResponse : IResult<TResponse> where THandler : notnull
    {
        var handlers = scopedServices.GetServices<THandler>().ToArray();
        if (handlers.Length != 1)
            throw new InvalidOperationException($"Expected exactly one handler for '{typeof(TRequest).FullName}', but found {handlers.Length}.");

        var behaviors = scopedServices.GetServices<IPipelineBehavior<TRequest, TResponse>>().ToArray();
        RequestHandlerDelegate<TResponse> next = () => invoke(handlers[0], request, cancellationToken);
        for (var index = behaviors.Length - 1; index >= 0; index--)
        {
            var behavior = behaviors[index];
            var following = next;
            next = () => behavior.HandleAsync(request, following, cancellationToken);
        }
        return next();
    }
}
