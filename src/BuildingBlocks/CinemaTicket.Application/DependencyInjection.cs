using System.Reflection;
using CinemaTicket.Application.Cqrs;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaTicket.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCinemaTicketApplication(this IServiceCollection services, params Assembly[] validatorAssemblies)
    {
        services.AddScoped<RequestPipeline>();
        services.AddScoped<ICommandDispatcher, CommandDispatcher>();
        services.AddScoped<IQueryDispatcher, QueryDispatcher>();

        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(OperationLoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(PerformanceBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        if (validatorAssemblies.Length > 0) services.AddValidatorsFromAssemblies(validatorAssemblies, ServiceLifetime.Scoped);
        return services;
    }

    public static IServiceCollection AddCommandHandler<TCommand, THandler>(this IServiceCollection services)
        where TCommand : ICommand where THandler : class, ICommandHandler<TCommand> =>
        services.AddScoped<ICommandHandler<TCommand>, THandler>();

    public static IServiceCollection AddCommandHandler<TCommand, TResponse, THandler>(this IServiceCollection services)
        where TCommand : ICommand<TResponse> where TResponse : notnull where THandler : class, ICommandHandler<TCommand, TResponse> =>
        services.AddScoped<ICommandHandler<TCommand, TResponse>, THandler>();

    public static IServiceCollection AddQueryHandler<TQuery, TResponse, THandler>(this IServiceCollection services)
        where TQuery : IQuery<TResponse> where TResponse : notnull where THandler : class, IQueryHandler<TQuery, TResponse> =>
        services.AddScoped<IQueryHandler<TQuery, TResponse>, THandler>();
}
