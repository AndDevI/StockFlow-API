using StockFlow.Domain.Exceptions;

namespace StockFlow.Domain.Validation;

internal static class QuantityRules
{
    internal static void EnsurePositive(int quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainValidationException("quantity", "A quantidade deve ser maior que zero.");
        }
    }
}
