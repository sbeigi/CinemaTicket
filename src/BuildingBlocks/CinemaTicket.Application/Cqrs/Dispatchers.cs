using System.Collections.Concurrent;
using System.Reflection;
using CinemaTicket.Application.Results;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaTicket.Application.Cqrs;

internal sealed class CommandDispatcher(RequestPipeline pipeline) : ICommandDispatcher
{
    public Task<Result> DispatchAsync(ICommand command, CancellationToken cancellationToken = default) =>
        DispatchPlan<ICommand, Result>.Execute(pipeline, command, cancellationToken);

    public Task<Result<T>> DispatchAsync<T>(ICommand<T> command, CancellationToken cancellationToken = default) where T : notnull =>
        DispatchPlan<ICommand<T>, Result<T>>.Execute(pipeline, command, cancellationToken);
}

internal sealed class QueryDispatcher(RequestPipeline pipeline) : IQueryDispatcher
{
    public Task<Result<T>> DispatchAsync<T>(IQuery<T> query, CancellationToken cancellationToken = default) where T : notnull =>
        DispatchPlan<IQuery<T>, Result<T>>.Execute(pipeline, query, cancellationToken);
}

internal static class DispatchPlan<TContract, TResult> where TResult : IResult<TResult>
{
    private delegate Task<TResult> Dispatch(RequestPipeline pipeline, TContract request, CancellationToken cancellationToken);

    // Open static delegates. The scope and request are passed on every call.
    private static readonly ConcurrentDictionary<Type, Dispatch> Plans = new();

    public static Task<TResult> Execute(RequestPipeline pipeline, TContract request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Plans.GetOrAdd(request.GetType(), Create)(pipeline, request, cancellationToken);
    }

    private static Dispatch Create(Type requestType)
    {
        var contract = typeof(TContract);
        var method = contract == typeof(ICommand) ? nameof(DispatchTargets.Command)
            : contract.GetGenericTypeDefinition() == typeof(ICommand<>) ? nameof(DispatchTargets.CommandWithResponse)
            : nameof(DispatchTargets.Query);
        Type[] arguments = contract == typeof(ICommand) ? [requestType] : [requestType, contract.GenericTypeArguments[0]];
        return typeof(DispatchTargets).GetMethod(method)!
            .MakeGenericMethod(arguments).CreateDelegate<Dispatch>();
    }
}

internal static class DispatchTargets
{
    public static Task<Result> Command<T>(RequestPipeline pipeline, ICommand request, CancellationToken token) where T : ICommand =>
        pipeline.ExecuteAsync<T, Result, ICommandHandler<T>>((T)request, static (handler, command, ct) => handler.HandleAsync(command, ct), token);

    public static Task<Result<T>> CommandWithResponse<TRequest, T>(RequestPipeline pipeline, ICommand<T> request, CancellationToken token)
        where TRequest : ICommand<T> where T : notnull =>
        pipeline.ExecuteAsync<TRequest, Result<T>, ICommandHandler<TRequest, T>>((TRequest)request, static (handler, command, ct) => handler.HandleAsync(command, ct), token);

    public static Task<Result<T>> Query<TRequest, T>(RequestPipeline pipeline, IQuery<T> request, CancellationToken token)
        where TRequest : IQuery<T> where T : notnull =>
        pipeline.ExecuteAsync<TRequest, Result<T>, IQueryHandler<TRequest, T>>((TRequest)request, static (handler, query, ct) => handler.HandleAsync(query, ct), token);
}
