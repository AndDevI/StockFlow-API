using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace StockFlow.IntegrationTests.Support;

internal sealed class RecordedLogs : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<LogRecord> _records = new();
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public IReadOnlyCollection<LogRecord> Records => _records;

    public string TextWithoutRequestPath =>
        string.Join(Environment.NewLine, _records.Select(record => record.TextWithoutRequestPath));

    public void Clear() => _records.Clear();

    public LogRecord SingleEvent(string eventName) =>
        Assert.Single(_records, record => record.EventId.Name == eventName);

    public ILogger CreateLogger(string categoryName) => new RecordingLogger(this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose()
    {
    }

    private static IEnumerable<KeyValuePair<string, object?>> FieldsOf(object? state) =>
        state as IEnumerable<KeyValuePair<string, object?>> ?? [new("Text", state)];

    private List<KeyValuePair<string, object?>> CurrentScope()
    {
        var fields = new List<KeyValuePair<string, object?>>();

        _scopes.ForEachScope((scope, collected) => collected.AddRange(FieldsOf(scope)), fields);

        return fields;
    }

    private sealed class RecordingLogger(RecordedLogs owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => owner._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            owner._records.Enqueue(new LogRecord(
                logLevel,
                eventId,
                formatter(state, exception),
                exception,
                FieldsOf(state).ToList(),
                owner.CurrentScope()));
    }
}
