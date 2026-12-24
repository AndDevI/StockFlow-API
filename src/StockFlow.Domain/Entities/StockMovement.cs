using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.Domain.Validation;

namespace StockFlow.Domain.Entities;

public sealed class StockMovement
{
    public const int ReasonMaxLength = 500;

    private StockMovement()
    {
    }

    public long Id { get; private set; }

    public long ProductId { get; private set; }

    public long? OrderId { get; private set; }

    public StockMovementType Type { get; private set; }

    public int Quantity { get; private set; }

    public string? Reason { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static void ValidateManual(StockMovementType type, int quantity, string? reason)
    {
        if (type is not (StockMovementType.ManualIn or StockMovementType.ManualOut))
        {
            throw new DomainValidationException("type", "O tipo deve ser manualIn ou manualOut.");
        }

        QuantityRules.EnsurePositive(quantity);
        TextRules.Required(reason, ReasonMaxLength, "reason");
    }

    internal static StockMovement CreateManual(
        long productId,
        StockMovementType type,
        int quantity,
        string reason,
        DateTime createdAt)
    {
        ValidateManual(type, quantity, reason);

        return new StockMovement
        {
            ProductId = productId,
            Type = type,
            Quantity = quantity,
            Reason = reason.Trim(),
            CreatedAt = createdAt
        };
    }

    internal static StockMovement CreateForOrder(
        long productId,
        long orderId,
        StockMovementType type,
        int quantity,
        DateTime createdAt)
    {
        QuantityRules.EnsurePositive(quantity);

        return new StockMovement
        {
            ProductId = productId,
            OrderId = orderId,
            Type = type,
            Quantity = quantity,
            CreatedAt = createdAt
        };
    }
}
