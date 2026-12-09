using CinemaTicket.Application.Results;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaTicket.Application.Cqrs;

internal sealed class RequestPipeline(IServiceProvider scopedServices)
{
    public Task<TResponse> ExecuteAsync<TRequest, TResponse>(TRequest request, RequestHandlerDelegate<TResponse> handler, CancellationToken cancellationToken)
        where TRequest : notnull where TResponse : IResult<TResponse>
    {
        var behaviors = scopedServices.GetServices<IPipelineBehavior<TRequest, TResponse>>().ToArray();
        RequestHandlerDelegate<TResponse> next = handler;
        for (var index = behaviors.Length - 1; index >= 0; index--)
        {
            var behavior = behaviors[index];
            var following = next;
            next = () => behavior.HandleAsync(request, following, cancellationToken);
        }
        return next();
    }
}
