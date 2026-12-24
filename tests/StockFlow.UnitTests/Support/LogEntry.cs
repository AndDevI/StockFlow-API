using Microsoft.Extensions.Logging;

namespace StockFlow.UnitTests.Support;

internal sealed record LogEntry(
    LogLevel Level,
    EventId EventId,
    string Message,
    IReadOnlyDictionary<string, object?> Fields);
