using System.Globalization;

namespace StockFlow.Api.Configuration;

public sealed class UtcDateTimeModelBinder : StrictQueryModelBinder
{
    private static readonly string[] Formats =
    [
        "yyyy-MM-dd",
        "yyyy-MM-ddTHH:mm:ssK",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFK"
    ];

    protected override string ErrorMessage =>
        "Use uma data ISO 8601, como 2026-01-10 ou 2026-01-10T12:00:00Z. Em um fuso positivo, envie o + como %2B.";

    protected override object? Parse(string text) =>
        DateTime.TryParseExact(
            text,
            Formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var value)
            ? value
            : null;
}
