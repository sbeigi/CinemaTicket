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

        var created = await commands.DispatchAsync(new RegisterCommand("item"));
        var voidResult = await commands.DispatchAsync(new VoidCommand());
        var queried = await queries.DispatchAsync(new FindQuery("item"));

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

        var failed = await dispatcher.DispatchAsync(new RegisterCommand(""));
        Assert.True(failed.IsFailure);
        Assert.Equal(ErrorType.Validation, failed.Error!.Type);
        Assert.DoesNotContain("handler", trace);

        trace.Clear();
        var success = await dispatcher.DispatchAsync(new RegisterCommand("ok"));
        Assert.True(success.IsSuccess);
        var ordered = trace.ToArray();
        Assert.Contains("logging-start", ordered);
        Assert.Contains("validation", ordered);
        Assert.Contains("custom-before", ordered);
        Assert.Contains("handler", ordered);
        Assert.Contains("custom-after", ordered);
        Assert.Contains("performance", ordered);
        Assert.Contains("logging-end", ordered);
        Assert.True(Array.IndexOf(ordered, "validation") < Array.IndexOf(ordered, "custom-before"));
        Assert.True(Array.IndexOf(ordered, "custom-before") < Array.IndexOf(ordered, "handler"));
        Assert.True(Array.IndexOf(ordered, "handler") < Array.IndexOf(ordered, "custom-after"));
        Assert.True(Array.IndexOf(ordered, "logging-start") < Array.IndexOf(ordered, "validation"));
        Assert.True(Array.IndexOf(ordered, "custom-after") < Array.IndexOf(ordered, "performance"));
        Assert.True(Array.IndexOf(ordered, "performance") < Array.IndexOf(ordered, "logging-end"));
        Assert.Equal(1, ordered.Count(item => item == "handler"));
    }

    [Fact]
    public async Task Model_and_field_errors_from_multiple_validators_are_returned_without_executing_handler()
    {
        var trace = new ConcurrentQueue<string>();
        using var provider = Services(trace).AddScoped<IValidator<RegisterCommand>, ModelValidator>().AddScoped<IValidator<RegisterCommand>, LegacyCodeValidator>().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().DispatchAsync(new RegisterCommand(""));
        Assert.True(result.IsFailure);
        Assert.Contains(result.Error!.ValidationErrors, e => e.Field == "$model" && e.Code == "Application.Validation.Invalid");
        Assert.Contains(result.Error.ValidationErrors, e => e.Field == "Name" && e.Code == "Test.Register.Name.Required");
        Assert.Contains(result.Error.ValidationErrors, e => e.Code == "Application.Validation.Invalid" && e.OriginalValidatorCode == "legacy-name");
        Assert.DoesNotContain("handler", trace);
    }

    [Fact]
    public void Root_resolution_is_rejected_when_scope_validation_is_enabled()
    {
        using var provider = Services().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<ICommandDispatcher>());
    }

    [Fact]
    public async Task Missing_and_duplicate_handlers_are_rejected()
    {
        using var missingProvider = BaseServices().BuildServiceProvider();
        using var missingScope = missingProvider.CreateScope();
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => missingScope.ServiceProvider.GetRequiredService<ICommandDispatcher>().DispatchAsync(new VoidCommand()));
        Assert.Contains("found 0", missing.Message, StringComparison.Ordinal);

        using var duplicateProvider = BaseServices()
            .AddScoped<ICommandHandler<VoidCommand>, VoidHandler>()
            .AddScoped<ICommandHandler<VoidCommand>, VoidHandler>()
            .BuildServiceProvider();
        using var duplicateScope = duplicateProvider.CreateScope();
        var duplicate = await Assert.ThrowsAsync<InvalidOperationException>(() => duplicateScope.ServiceProvider.GetRequiredService<ICommandDispatcher>().DispatchAsync(new VoidCommand()));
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
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().DispatchAsync(new CancelableCommand(), cancellation.Token));

        var exception = new InvalidOperationException("sentinel");
        using var throwsProvider = BaseServices().AddCommandHandler<ThrowsCommand, ThrowsHandler>().BuildServiceProvider();
        using var throwsScope = throwsProvider.CreateScope();
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => throwsScope.ServiceProvider.GetRequiredService<ICommandDispatcher>().DispatchAsync(new ThrowsCommand(exception)));
        Assert.Same(exception, actual);
    }

    [Fact]
    public async Task Interface_typed_void_command_resolves_its_concrete_handler()
    {
        using var provider = Services().BuildServiceProvider();
        using var scope = provider.CreateScope();
        ICommand command = new VoidCommand();
        Assert.True((await scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().DispatchAsync(command)).IsSuccess);
    }

    [Fact]
    public async Task Interface_typed_response_command_resolves_its_concrete_handler()
    {
        using var provider = Services().BuildServiceProvider();
        using var scope = provider.CreateScope();
        ICommand<Guid> command = new RegisterCommand("item");
        Result<Guid> result = await scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().DispatchAsync(command);
        Assert.NotEqual(Guid.Empty, result.Value);
    }

    [Fact]
    public async Task Interface_typed_query_resolves_its_concrete_handler()
    {
        using var provider = Services().BuildServiceProvider();
        using var scope = provider.CreateScope();
        IQuery<string> query = new FindQuery("item");
        Result<string> result = await scope.ServiceProvider.GetRequiredService<IQueryDispatcher>().DispatchAsync(query);
        Assert.Equal("item", result.Value);
    }

    [Fact]
    public async Task Duplicate_response_command_and_query_handlers_are_rejected_before_validation()
    {
        using var provider = Services()
            .AddCommandHandler<RegisterCommand, Guid, RegisterHandler>()
            .AddQueryHandler<FindQuery, string, FindHandler>()
            .BuildServiceProvider();
        using var scope = provider.CreateScope();
        var commands = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var queries = scope.ServiceProvider.GetRequiredService<IQueryDispatcher>();
        Assert.Contains("found 2", (await Assert.ThrowsAsync<InvalidOperationException>(
            () => commands.DispatchAsync(new RegisterCommand("")))).Message, StringComparison.Ordinal);
        Assert.Contains("found 2", (await Assert.ThrowsAsync<InvalidOperationException>(
            () => queries.DispatchAsync(new FindQuery("item")))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Concurrent_scopes_use_their_own_dependencies_with_the_same_dispatch_plan()
    {
        using var provider = BaseServices().AddScoped<ScopeMarker>()
            .AddQueryHandler<ScopeQuery, ScopeMarker, ScopeQueryHandler>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstDispatch = first.ServiceProvider.GetRequiredService<IQueryDispatcher>().DispatchAsync(new ScopeQuery(release.Task));
        var secondDispatch = second.ServiceProvider.GetRequiredService<IQueryDispatcher>().DispatchAsync(new ScopeQuery(release.Task));
        release.SetResult();

        var results = await Task.WhenAll(firstDispatch, secondDispatch);
        Assert.Same(first.ServiceProvider.GetRequiredService<ScopeMarker>(), results[0].Value);
        Assert.Same(second.ServiceProvider.GetRequiredService<ScopeMarker>(), results[1].Value);
        Assert.NotSame(results[0].Value, results[1].Value);
    }

    [Fact]
    public void Build_validation_rejects_a_singleton_capturing_the_dispatcher()
    {
        var error = Assert.Throws<AggregateException>(() => BaseServices().AddSingleton<CaptiveConsumer>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }));
        Assert.Contains("Cannot consume scoped service", error.ToString(), StringComparison.Ordinal);
        Assert.Contains(nameof(ICommandDispatcher), error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validation_receives_the_dispatch_token_and_cancellation_does_not_execute_handler()
    {
        var observed = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var trace = new ConcurrentQueue<string>();
        using var provider = Services(trace).AddSingleton(observed)
            .AddScoped<IValidator<RegisterCommand>, CancelingValidator>().BuildServiceProvider();
        using var scope = provider.CreateScope();
        using var cancellation = new CancellationTokenSource();
        var dispatch = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>()
            .DispatchAsync(new RegisterCommand("item"), cancellation.Token);
        Assert.Equal(cancellation.Token, await observed.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await cancellation.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dispatch);
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.DoesNotContain("handler", trace);
    }

    [Theory]
    [InlineData("success", true)]
    [InlineData("failure", true)]
    [InlineData("exception", false)]
    [InlineData("cancellation", false)]
    public async Task Timing_is_logged_once_for_every_outcome_without_logging_the_exception(string outcome, bool completes)
    {
        var trace = new ConcurrentQueue<string>();
        using var provider = BaseServices(trace).AddCommandHandler<OutcomeCommand, OutcomeHandler>().BuildServiceProvider();
        using var scope = provider.CreateScope();
        using var cancellation = new CancellationTokenSource();
        if (outcome == "cancellation") cancellation.Cancel();
        var dispatch = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>()
            .DispatchAsync(new OutcomeCommand(outcome), cancellation.Token);
        if (outcome == "exception")
            await Assert.ThrowsAsync<InvalidOperationException>(() => dispatch);
        else if (outcome == "cancellation")
            Assert.Equal(cancellation.Token, (await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dispatch)).CancellationToken);
        else
            Assert.Equal(outcome == "success", (await dispatch).IsSuccess);

        Assert.Single(trace, item => item == "performance");
        Assert.Equal(completes, trace.Contains("logging-end"));
        Assert.DoesNotContain("exception-log", trace);
    }

    private sealed class CancelingValidator : AbstractValidator<RegisterCommand>
    {
        public CancelingValidator(TaskCompletionSource<CancellationToken> observed) =>
            RuleFor(command => command.Name).MustAsync(async (_, token) =>
            {
                observed.SetResult(token);
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return true;
            });
    }

    private sealed record ScopeQuery(Task Release) : IQuery<ScopeMarker>;
    private sealed class ScopeMarker { }
    private sealed class CaptiveConsumer(ICommandDispatcher dispatcher)
    {
        public ICommandDispatcher Dispatcher { get; } = dispatcher;
    }

    private sealed class ScopeQueryHandler(ScopeMarker marker) : IQueryHandler<ScopeQuery, ScopeMarker>
    {
        public async Task<Result<ScopeMarker>> HandleAsync(ScopeQuery query, CancellationToken cancellationToken)
        {
            await query.Release.WaitAsync(cancellationToken);
            return Result.Success(marker);
        }
    }

    private sealed record OutcomeCommand(string Outcome) : ICommand;

    private sealed class OutcomeHandler : ICommandHandler<OutcomeCommand>
    {
        public Task<Result> HandleAsync(OutcomeCommand command, CancellationToken cancellationToken) =>
            command.Outcome switch
            {
                "success" => Task.FromResult(Result.Success()),
                "failure" => Task.FromResult(Result.Failure(new Error("Test.Conflict", "Already exists.", ErrorType.Conflict))),
                "exception" => Task.FromException<Result>(new InvalidOperationException("Handler fault")),
                _ => Task.FromCanceled<Result>(cancellationToken)
            };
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

    private sealed class ModelValidator : AbstractValidator<RegisterCommand>
    {
        public ModelValidator() => RuleFor(command => command).Must(_ => false).WithMessage("Invalid request.");
    }

    private sealed class LegacyCodeValidator : AbstractValidator<RegisterCommand>
    {
        public LegacyCodeValidator() => RuleFor(command => command.Name).NotEmpty().WithErrorCode("legacy-name");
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
            if (exception is not null) trace.Enqueue("exception-log");
            var message = formatter(state, exception);
            if (message.StartsWith("Starting application operation", StringComparison.Ordinal)) trace.Enqueue("logging-start");
            else if (message.Contains(" took ", StringComparison.Ordinal)) trace.Enqueue("performance");
            else if (message.StartsWith("Application operation", StringComparison.Ordinal)) trace.Enqueue("logging-end");
        }
    }
}
