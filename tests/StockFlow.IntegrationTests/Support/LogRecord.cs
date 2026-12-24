using Microsoft.Extensions.Logging;

namespace StockFlow.IntegrationTests.Support;

internal sealed record LogRecord(
    LogLevel Level,
    EventId EventId,
    string Message,
    Exception? Exception,
    IReadOnlyList<KeyValuePair<string, object?>> Fields,
    IReadOnlyList<KeyValuePair<string, object?>> Scope)
{
    private const string RequestPath = "RequestPath";

    public string TextWithoutRequestPath =>
        string.Join(
            Environment.NewLine,
            Fields.Concat(Scope)
                .Where(entry => entry.Key != RequestPath)
                .Select(entry => $"{entry.Key}={entry.Value}")
                .Prepend($"{EventId.Name} {Message} {Exception}"));

    public object? ScopeValue(string key) => Scope.LastOrDefault(entry => entry.Key == key).Value;

    public object? FieldValue(string key) => Fields.LastOrDefault(entry => entry.Key == key).Value;
}
