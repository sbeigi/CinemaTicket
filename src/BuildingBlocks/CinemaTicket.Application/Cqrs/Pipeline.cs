using CinemaTicket.Application.Results;

namespace CinemaTicket.Application.Cqrs;

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

public interface IPipelineBehavior<in TRequest, TResponse> where TRequest : notnull where TResponse : IResult<TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}

public interface ICommandDispatcher
{
    Task<Result> DispatchAsync(ICommand command, CancellationToken cancellationToken = default);
    Task<Result<TResponse>> DispatchAsync<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) where TResponse : notnull;
}

public interface IQueryDispatcher
{
    Task<Result<TResponse>> DispatchAsync<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default) where TResponse : notnull;
}
