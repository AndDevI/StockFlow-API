namespace StockFlow.Domain.Validation;

internal static class BrazilianStates
{
    private static readonly HashSet<string> Codes = new(StringComparer.Ordinal)
    {
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
        "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO"
    };

    internal static bool Contains(string state) => Codes.Contains(state);
}
