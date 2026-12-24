using System.Text.Json;

namespace StockFlow.UnitTests.Support;

internal static class Snapshot
{
    public static string Of(params object[] entities) => JsonSerializer.Serialize(entities);
}
