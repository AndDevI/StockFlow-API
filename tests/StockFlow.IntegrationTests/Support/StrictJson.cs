using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StockFlow.IntegrationTests.Support;

internal static class StrictJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new UtcOnlyConverter() }
    };

    public static T Read<T>(string text)
        where T : notnull =>
        JsonSerializer.Deserialize<T>(text, Options)
            ?? throw new JsonException("O corpo da resposta é nulo.");

    private sealed class UtcOnlyConverter : JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.GetString() ?? string.Empty;

            Assert.EndsWith("Z", text, StringComparison.Ordinal);

            return DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
            throw new NotSupportedException();
    }
}
