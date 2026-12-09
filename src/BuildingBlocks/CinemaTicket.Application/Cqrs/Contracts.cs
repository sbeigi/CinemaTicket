using CinemaTicket.Application.Results;

namespace CinemaTicket.Application.Cqrs;

public interface IRequest<TResponse> where TResponse : IResult<TResponse> { }
public interface ICommand : IRequest<Result> { }
public interface ICommand<TResponse> : IRequest<Result<TResponse>> where TResponse : notnull { }
public interface IQuery<TResponse> : IRequest<Result<TResponse>> where TResponse : notnull { }

public interface ICommandHandler<in TCommand> where TCommand : ICommand
{
    Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand, TResponse> where TCommand : ICommand<TResponse> where TResponse : notnull
{
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface IQueryHandler<in TQuery, TResponse> where TQuery : IQuery<TResponse> where TResponse : notnull
{
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
