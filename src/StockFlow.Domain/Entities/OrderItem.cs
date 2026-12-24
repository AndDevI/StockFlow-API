namespace StockFlow.Domain.Entities;

public sealed class OrderItem
{
    private OrderItem()
    {
    }

    public long Id { get; private set; }

    public long OrderId { get; private set; }

    public long ProductId { get; private set; }

    public int Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    internal static OrderItem Create(Product product, int quantity) =>
        new() { ProductId = product.Id, Quantity = quantity, UnitPrice = product.UnitPrice };
}
