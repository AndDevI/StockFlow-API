using Microsoft.Extensions.Logging;

namespace StockFlow.UnitTests.Support;

internal sealed class RecordingLogger<T> : ILogger<T>
{
    public List<LogEntry> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var fields = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(state)
            .Where(field => field.Key != "{OriginalFormat}")
            .ToDictionary(field => field.Key, field => field.Value);

        Entries.Add(new LogEntry(logLevel, eventId, formatter(state, exception), fields));
    }

    public void AssertSingle(int eventId, string eventName, params (string Key, object? Value)[] fields)
    {
        var entry = Assert.Single(Entries);

        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(eventId, entry.EventId.Id);
        Assert.Equal(eventName, entry.EventId.Name);
        Assert.Equal(fields.ToDictionary(field => field.Key, field => field.Value), entry.Fields);
    }
}
