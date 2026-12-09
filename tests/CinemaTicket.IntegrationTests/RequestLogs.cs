using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace CinemaTicket.IntegrationTests;

public sealed class RequestLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<Entry> _entries = new();
    private readonly TaskCompletionSource _abortLogged = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Entry[] Entries => _entries.ToArray();
    public Task AbortLogged => _abortLogged.Task;
    public ILogger CreateLogger(string categoryName) => new Capture(categoryName, this);
    public void Dispose() { }

    public sealed record Entry(string Category, LogLevel Level, string Message, Exception? Exception);

    private sealed class Capture(string category, RequestLogs owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            owner._entries.Enqueue(new(category, logLevel, message, exception));
            if (message.StartsWith("Request aborted by client.", StringComparison.Ordinal))
                owner._abortLogged.TrySetResult();
        }
    }
}
