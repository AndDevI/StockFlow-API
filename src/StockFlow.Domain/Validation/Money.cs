using StockFlow.Domain.Exceptions;

namespace StockFlow.Domain.Validation;

public static class Money
{
    public const int Precision = 18;
    public const int Scale = 2;
    public const decimal MaxValue = 9_999_999_999_999_999.99m;

    internal static decimal EnsureUnitPrice(decimal value)
    {
        if (value <= 0)
        {
            throw InvalidUnitPrice("O preço unitário deve ser maior que zero.");
        }

        if (value > MaxValue)
        {
            throw InvalidUnitPrice("O preço unitário excede o limite permitido.");
        }

        var rounded = decimal.Round(value, Scale);

        if (rounded != value)
        {
            throw InvalidUnitPrice("O preço unitário deve ter no máximo duas casas decimais.");
        }

        return rounded;
    }

    internal static decimal EnsureTotal(decimal value)
    {
        if (value > MaxValue)
        {
            throw new DomainValidationException(
                DomainErrorCodes.OrderTotalOverflow,
                "items",
                "O total do pedido excede o limite permitido.");
        }

        return value;
    }

    private static DomainValidationException InvalidUnitPrice(string message) => new("unitPrice", message);
}
