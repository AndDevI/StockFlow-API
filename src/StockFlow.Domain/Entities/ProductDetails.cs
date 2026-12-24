using StockFlow.Domain.Exceptions;
using StockFlow.Domain.Validation;

namespace StockFlow.Domain.Entities;

public sealed class ProductDetails
{
    public const int SkuMaxLength = 50;
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 1000;

    private ProductDetails(string sku, string name, string? description, decimal unitPrice)
    {
        Sku = sku;
        Name = name;
        Description = description;
        UnitPrice = unitPrice;
    }

    public string Sku { get; }

    public string Name { get; }

    public string? Description { get; }

    public decimal UnitPrice { get; }

    public static ProductDetails Create(string? sku, string? name, string? description, decimal unitPrice) =>
        new(
            ValidateSku(sku),
            TextRules.Required(name, NameMaxLength, "name"),
            TextRules.Optional(description, DescriptionMaxLength, "description"),
            Money.EnsureUnitPrice(unitPrice));

    public static string NormalizeSku(string sku) => sku.Trim().ToUpperInvariant();

    private static string ValidateSku(string? sku)
    {
        var normalized = NormalizeSku(TextRules.Required(sku, SkuMaxLength, "sku"));

        if (!normalized.All(IsAllowedInSku))
        {
            throw new DomainValidationException(
                "sku",
                "O SKU deve conter apenas letras sem acento, números, ponto, sublinhado e hífen.");
        }

        return normalized;
    }

    private static bool IsAllowedInSku(char character) =>
        char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character) || character is '.' or '_' or '-';
}
