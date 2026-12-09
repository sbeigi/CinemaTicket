using System.Collections.Concurrent;
using CinemaTicket.Application;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Application.Results;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CinemaTicket.UnitTests.Application;

public sealed class CqrsDispatcherTests
{
    [Fact]
    public async Task Command_query_and_void_command_dispatch_to_scoped_handlers()
    {
        using var provider = Services().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var commands = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var queries = scope.ServiceProvider.GetRequiredService<IQueryDispatcher>();

        var created = await commands.SendAsync<RegisterCommand, Guid>(new("item"));
        var voidResult = await commands.SendAsync(new VoidCommand());
        var queried = await queries.AskAsync<FindQuery, string>(new("item"));

        Assert.True(created.IsSuccess);
        Assert.True(voidResult.IsSuccess);
        Assert.Equal("item", queried.Value);
    }

    [Fact]
    public async Task Validation_short_circuits_handler_and_pipeline_order_is_deterministic()
    {
        var trace = new ConcurrentQueue<string>();
        using var provider = Services(trace).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();

        var failed = await dispatcher.SendAsync<RegisterCommand, Guid>(new(""));
        Assert.True(failed.IsFailure);
        Assert.Equal(ErrorType.Validation, failed.Error!.Type);
        Assert.DoesNotContain("handler", trace);

        trace.Clear();
        var success = await dispatcher.SendAsync<RegisterCommand, Guid>(new("ok"));
        Assert.True(success.IsSuccess);
        var ordered = trace.ToArray();
        Assert.True(Array.IndexOf(ordered, "validation") < Array.IndexOf(ordered, "custom-before"));
        Assert.True(Array.IndexOf(ordered, "custom-before") < Array.IndexOf(ordered, "handler"));
        Assert.True(Array.IndexOf(ordered, "handler") < Array.IndexOf(ordered, "custom-after"));
        Assert.True(Array.IndexOf(ordered, "logging-start") < Array.IndexOf(ordered, "validation"));
        Assert.True(Array.IndexOf(ordered, "custom-after") < Array.IndexOf(ordered, "performance"));
        Assert.True(Array.IndexOf(ordered, "performance") < Array.IndexOf(ordered, "logging-end"));
        Assert.Equal(1, ordered.Count(item => item == "handler"));
    }

    [Fact]
    public async Task Missing_and_duplicate_handlers_are_rejected()
    {
        using var missingProvider = BaseServices().BuildServiceProvider();
        using var missingScope = missingProvider.CreateScope();
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => missingScope.ServiceProvider.GetRequiredService<ICommandDispatcher>().SendAsync(new VoidCommand()));
        Assert.Contains("found 0", missing.Message, StringComparison.Ordinal);

        using var duplicateProvider = BaseServices()
            .AddScoped<ICommandHandler<VoidCommand>, VoidHandler>()
            .AddScoped<ICommandHandler<VoidCommand>, VoidHandler>()
            .BuildServiceProvider();
        using var duplicateScope = duplicateProvider.CreateScope();
        var duplicate = await Assert.ThrowsAsync<InvalidOperationException>(() => duplicateScope.ServiceProvider.GetRequiredService<ICommandDispatcher>().SendAsync(new VoidCommand()));
        Assert.Contains("found 2", duplicate.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Dispatchers_and_handlers_follow_scoped_lifetimes()
    {
        using var provider = Services().BuildServiceProvider();
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var firstDispatcher = firstScope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        Assert.Same(firstDispatcher, firstScope.ServiceProvider.GetRequiredService<ICommandDispatcher>());
        Assert.NotSame(firstDispatcher, secondScope.ServiceProvider.GetRequiredService<ICommandDispatcher>());
        var firstHandler = firstScope.ServiceProvider.GetRequiredService<ICommandHandler<RegisterCommand, Guid>>();
        Assert.Same(firstHandler, firstScope.ServiceProvider.GetRequiredService<ICommandHandler<RegisterCommand, Guid>>());
        Assert.NotSame(firstHandler, secondScope.ServiceProvider.GetRequiredService<ICommandHandler<RegisterCommand, Guid>>());
    }

    [Fact]
    public async Task Cancellation_and_handler_exceptions_propagate()
    {
        using var provider = BaseServices().AddCommandHandler<CancelableCommand, CancelableHandler>().BuildServiceProvider();
        using var scope = provider.CreateScope();
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().SendAsync(new CancelableCommand(), cancellation.Token));

        var exception = new InvalidOperationException("sentinel");
        using var throwsProvider = BaseServices().AddCommandHandler<ThrowsCommand, ThrowsHandler>().BuildServiceProvider();
        using var throwsScope = throwsProvider.CreateScope();
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => throwsScope.ServiceProvider.GetRequiredService<ICommandDispatcher>().SendAsync(new ThrowsCommand(exception)));
        Assert.Same(exception, actual);
    }

    private static IServiceCollection BaseServices(ConcurrentQueue<string>? trace = null) => new ServiceCollection()
        .AddLogging(options =>
        {
            options.SetMinimumLevel(LogLevel.Debug);
            if (trace is not null) options.AddProvider(new TraceLoggerProvider(trace));
        })
        .AddCinemaTicketApplication();

    private static IServiceCollection Services(ConcurrentQueue<string>? trace = null)
    {
        trace ??= new ConcurrentQueue<string>();
        var services = BaseServices(trace)
            .AddSingleton(trace)
            .AddCommandHandler<RegisterCommand, Guid, RegisterHandler>()
            .AddCommandHandler<VoidCommand, VoidHandler>()
            .AddQueryHandler<FindQuery, string, FindHandler>()
            .AddScoped<IValidator<RegisterCommand>, RegisterValidator>()
            .AddScoped<IPipelineBehavior<RegisterCommand, Result<Guid>>, TraceBehavior>();
        return services;
    }

    private sealed record RegisterCommand(string Name) : ICommand<Guid>;
    private sealed record VoidCommand : ICommand;
    private sealed record FindQuery(string Name) : IQuery<string>;
    private sealed record CancelableCommand : ICommand;
    private sealed record ThrowsCommand(Exception Exception) : ICommand;

    private sealed class RegisterHandler(ConcurrentQueue<string> trace) : ICommandHandler<RegisterCommand, Guid>
    {
        public Task<Result<Guid>> HandleAsync(RegisterCommand command, CancellationToken cancellationToken)
        {
            trace.Enqueue("handler"); return Task.FromResult(Result.Success(Guid.NewGuid()));
        }
    }

    private sealed class VoidHandler : ICommandHandler<VoidCommand>
    {
        public Task<Result> HandleAsync(VoidCommand command, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
    }

    private sealed class FindHandler : IQueryHandler<FindQuery, string>
    {
        public Task<Result<string>> HandleAsync(FindQuery query, CancellationToken cancellationToken) => Task.FromResult(Result.Success(query.Name));
    }

    private sealed class CancelableHandler : ICommandHandler<CancelableCommand>
    {
        public Task<Result> HandleAsync(CancelableCommand command, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(Result.Success());
        }
    }

    private sealed class ThrowsHandler : ICommandHandler<ThrowsCommand>
    {
        public Task<Result> HandleAsync(ThrowsCommand command, CancellationToken cancellationToken) => Task.FromException<Result>(command.Exception);
    }

    private sealed class RegisterValidator : AbstractValidator<RegisterCommand>
    {
        public RegisterValidator(ConcurrentQueue<string> trace)
        {
            RuleFor(command => command.Name).Must(name =>
            {
                trace.Enqueue("validation"); return !string.IsNullOrWhiteSpace(name);
            }).WithMessage("Name is required.").WithErrorCode("Test.Register.Name.Required");
        }
    }

    private sealed class TraceBehavior(ConcurrentQueue<string> trace) : IPipelineBehavior<RegisterCommand, Result<Guid>>
    {
        public async Task<Result<Guid>> HandleAsync(RegisterCommand request, RequestHandlerDelegate<Result<Guid>> next, CancellationToken cancellationToken)
        {
            trace.Enqueue("custom-before"); var result = await next(); trace.Enqueue("custom-after"); return result;
        }
    }

    private sealed class TraceLoggerProvider(ConcurrentQueue<string> trace) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new TraceLogger(trace);
        public void Dispose() { }
    }

    private sealed class TraceLogger(ConcurrentQueue<string> trace) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            if (message.StartsWith("Starting application operation", StringComparison.Ordinal)) trace.Enqueue("logging-start");
            else if (message.Contains(" took ", StringComparison.Ordinal)) trace.Enqueue("performance");
            else if (message.StartsWith("Application operation", StringComparison.Ordinal)) trace.Enqueue("logging-end");
        }
    }
}
