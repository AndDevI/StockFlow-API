using System.Text.Json;
using System.Text.Json.Serialization;

namespace StockFlow.Infrastructure.Integrations;

internal sealed record ViaCepResponse(
    [property: JsonPropertyName("logradouro")] string? Street,
    [property: JsonPropertyName("bairro")] string? Neighborhood,
    [property: JsonPropertyName("localidade")] string? City,
    [property: JsonPropertyName("uf")] string? State,
    [property: JsonPropertyName("erro")] JsonElement? Error)
{
    public bool IsNotFound =>
        Error is { } error
        && string.Equals(error.GetRawText().Trim('"'), bool.TrueString, StringComparison.OrdinalIgnoreCase);
}
