using CinemaTicket.Application.Results;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaTicket.Application.Cqrs;

internal sealed class CommandDispatcher(IServiceProvider scopedServices, RequestPipeline pipeline) : ICommandDispatcher
{
    public Task<Result> SendAsync<TCommand>(TCommand command, CancellationToken cancellationToken = default) where TCommand : ICommand
    {
        var handlers = scopedServices.GetServices<ICommandHandler<TCommand>>().ToArray();
        if (handlers.Length != 1) throw HandlerCountException(typeof(TCommand), handlers.Length);
        var handler = handlers[0];
        return pipeline.ExecuteAsync<TCommand, Result>(command, () => handler.HandleAsync(command, cancellationToken), cancellationToken);
    }

    public Task<Result<TResponse>> SendAsync<TCommand, TResponse>(TCommand command, CancellationToken cancellationToken = default)
        where TCommand : ICommand<TResponse> where TResponse : notnull
    {
        var handlers = scopedServices.GetServices<ICommandHandler<TCommand, TResponse>>().ToArray();
        if (handlers.Length != 1) throw HandlerCountException(typeof(TCommand), handlers.Length);
        var handler = handlers[0];
        return pipeline.ExecuteAsync<TCommand, Result<TResponse>>(command, () => handler.HandleAsync(command, cancellationToken), cancellationToken);
    }

    private static InvalidOperationException HandlerCountException(Type commandType, int count) =>
        new($"Expected exactly one handler for '{commandType.FullName}', but found {count}.");
}

internal sealed class QueryDispatcher(IServiceProvider scopedServices, RequestPipeline pipeline) : IQueryDispatcher
{
    public Task<Result<TResponse>> AskAsync<TQuery, TResponse>(TQuery query, CancellationToken cancellationToken = default)
        where TQuery : IQuery<TResponse> where TResponse : notnull
    {
        var handlers = scopedServices.GetServices<IQueryHandler<TQuery, TResponse>>().ToArray();
        if (handlers.Length != 1) throw new InvalidOperationException($"Expected exactly one handler for '{typeof(TQuery).FullName}', but found {handlers.Length}.");
        var handler = handlers[0];
        return pipeline.ExecuteAsync<TQuery, Result<TResponse>>(query, () => handler.HandleAsync(query, cancellationToken), cancellationToken);
    }
}
