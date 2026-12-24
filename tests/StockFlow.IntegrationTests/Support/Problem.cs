namespace StockFlow.IntegrationTests.Support;

internal sealed record Problem(
    string Detail,
    string TraceId,
    IReadOnlyDictionary<string, string[]> Errors);
