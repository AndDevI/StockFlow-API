namespace StockFlow.Api.Contracts;

internal static class QueryText
{
    internal static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
