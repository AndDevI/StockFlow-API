using StockFlow.Domain.Exceptions;

namespace StockFlow.Domain.Validation;

internal static class TextRules
{
    internal static string Required(string? value, int maxLength, string field) =>
        Optional(value, maxLength, field)
            ?? throw new DomainValidationException(field, $"O campo {field} é obrigatório.");

    internal static string? Optional(string? value, int maxLength, string field)
    {
        var text = value?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text.Length > maxLength)
        {
            throw new DomainValidationException(field, $"O campo {field} deve ter no máximo {maxLength} caracteres.");
        }

        return text;
    }
}
