using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.Domain.Validation;

namespace StockFlow.Domain.Entities;

public sealed class Product
{
    private Product()
    {
    }

    public long Id { get; private set; }

    public string Sku { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public decimal UnitPrice { get; private set; }

    public int StockQuantity { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? UpdatedAt { get; private set; }

    public static Product Create(ProductDetails details, DateTime createdAt)
    {
        var product = new Product { IsActive = true, CreatedAt = createdAt };

        product.Apply(details);

        return product;
    }

    public void ChangeDetails(ProductDetails details, DateTime updatedAt)
    {
        Apply(details);
        UpdatedAt = updatedAt;
    }

    public bool ChangeStatus(bool isActive, DateTime updatedAt)
    {
        if (IsActive == isActive)
        {
            return false;
        }

        IsActive = isActive;
        UpdatedAt = updatedAt;

        return true;
    }

    public StockMovement AddStock(int quantity, string reason, DateTime occurredAt) =>
        Increase(StockMovement.CreateManual(Id, StockMovementType.ManualIn, quantity, reason, occurredAt));

    public StockMovement RemoveStock(int quantity, string reason, DateTime occurredAt) =>
        Decrease(StockMovement.CreateManual(Id, StockMovementType.ManualOut, quantity, reason, occurredAt));

    internal StockMovement RemoveStockForOrder(long orderId, int quantity, DateTime occurredAt) =>
        Decrease(StockMovement.CreateForOrder(Id, orderId, StockMovementType.OrderOut, quantity, occurredAt));

    internal StockMovement RestoreStockForOrder(long orderId, int quantity, DateTime occurredAt) =>
        Increase(StockMovement.CreateForOrder(Id, orderId, StockMovementType.OrderReversal, quantity, occurredAt));

    internal void EnsureActive()
    {
        if (!IsActive)
        {
            throw new BusinessRuleException(DomainErrorCodes.ProductInactive, $"O produto {Id} está inativo.");
        }
    }

    internal void EnsureCanIncrease(int quantity)
    {
        QuantityRules.EnsurePositive(quantity);

        if (quantity > int.MaxValue - StockQuantity)
        {
            throw new BusinessRuleException(
                DomainErrorCodes.StockLimitExceeded,
                $"O saldo do produto {Id} excederia o limite de {int.MaxValue} unidades.");
        }
    }

    internal void EnsureCanDecrease(int quantity)
    {
        QuantityRules.EnsurePositive(quantity);
        EnsureActive();

        if (quantity > StockQuantity)
        {
            throw new BusinessRuleException(
                DomainErrorCodes.InsufficientStock,
                $"Estoque insuficiente para o produto {Id}: disponível {StockQuantity}, solicitado {quantity}.");
        }
    }

    private StockMovement Increase(StockMovement movement)
    {
        EnsureCanIncrease(movement.Quantity);
        StockQuantity += movement.Quantity;

        return movement;
    }

    private StockMovement Decrease(StockMovement movement)
    {
        EnsureCanDecrease(movement.Quantity);
        StockQuantity -= movement.Quantity;

        return movement;
    }

    private void Apply(ProductDetails details)
    {
        Sku = details.Sku;
        Name = details.Name;
        Description = details.Description;
        UnitPrice = details.UnitPrice;
    }
}
