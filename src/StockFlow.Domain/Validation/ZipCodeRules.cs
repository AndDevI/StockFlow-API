using StockFlow.Domain.Exceptions;

namespace StockFlow.Domain.Validation;

public static class ZipCodeRules
{
    public const int Length = 8;

    private const int HyphenPosition = 5;

    public static string Normalize(string? value)
    {
        var text = value?.Trim(' ') ?? string.Empty;
        var digits = text.Length == Length + 1 && text[HyphenPosition] == '-'
            ? text.Remove(HyphenPosition, 1)
            : text;

        if (digits.Length != Length || !digits.All(char.IsAsciiDigit))
        {
            throw new DomainValidationException("zipCode", "O CEP deve ter oito dígitos, no formato 00000000 ou 00000-000.");
        }

        return digits;
    }
}
