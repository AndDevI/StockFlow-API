using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.Domain.Validation;

namespace StockFlow.Domain.Entities;

public sealed class Order
{
    public const int MaxItems = 100;

    private readonly List<OrderItem> _items = [];

    private Order()
    {
    }

    public long Id { get; private set; }

    public long CustomerId { get; private set; }

    public OrderStatus Status { get; private set; }

    public decimal TotalAmount { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? ConfirmedAt { get; private set; }

    public DateTime? CanceledAt { get; private set; }

    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    public static void ValidateLines(IReadOnlyCollection<OrderLine> lines)
    {
        if (lines.Count is < 1 or > MaxItems)
        {
            throw new DomainValidationException("items", $"O pedido deve ter de 1 a {MaxItems} itens.");
        }

        var productIds = new HashSet<long>();

        foreach (var line in lines)
        {
            if (line.Quantity <= 0)
            {
                throw new DomainValidationException(
                    "items",
                    $"A quantidade do produto {line.ProductId} deve ser maior que zero.");
            }

            if (!productIds.Add(line.ProductId))
            {
                throw new DomainValidationException(
                    "items",
                    $"O produto {line.ProductId} aparece mais de uma vez no pedido.");
            }
        }
    }

    public static Order Create(
        Customer customer,
        IReadOnlyCollection<Product> products,
        IReadOnlyCollection<OrderLine> lines,
        DateTime createdAt)
    {
        ValidateLines(lines);
        customer.EnsureActive();

        var requested = lines
            .Select(line => (Product: FindProduct(products, line.ProductId), line.Quantity))
            .ToList();

        requested.ForEach(line => line.Product.EnsureActive());

        var order = new Order { CustomerId = customer.Id, Status = OrderStatus.Pending, CreatedAt = createdAt };

        foreach (var (product, quantity) in requested)
        {
            order.AddItem(OrderItem.Create(product, quantity));
        }

        return order;
    }

    public IReadOnlyList<StockMovement> Confirm(
        Customer customer,
        IReadOnlyCollection<Product> products,
        DateTime confirmedAt)
    {
        if (Status != OrderStatus.Pending)
        {
            throw new BusinessRuleException(
                DomainErrorCodes.InvalidOrderState,
                "Somente pedidos pendentes podem ser confirmados.");
        }

        customer.EnsureActive();

        var requested = MatchItems(products);

        requested.ForEach(line => line.Product.EnsureActive());
        requested.ForEach(line => line.Product.EnsureCanDecrease(line.Quantity));

        var movements = requested
            .Select(line => line.Product.RemoveStockForOrder(Id, line.Quantity, confirmedAt))
            .ToList();

        Status = OrderStatus.Confirmed;
        ConfirmedAt = confirmedAt;

        return movements;
    }

    public IReadOnlyList<StockMovement> Cancel(IReadOnlyCollection<Product> products, DateTime canceledAt)
    {
        if (Status == OrderStatus.Canceled)
        {
            throw new BusinessRuleException(DomainErrorCodes.InvalidOrderState, "O pedido já está cancelado.");
        }

        var movements = Status == OrderStatus.Confirmed ? RestoreStock(products, canceledAt) : [];

        Status = OrderStatus.Canceled;
        CanceledAt = canceledAt;

        return movements;
    }

    private static Product FindProduct(IReadOnlyCollection<Product> products, long productId) =>
        products.Single(product => product.Id == productId);

    private List<StockMovement> RestoreStock(IReadOnlyCollection<Product> products, DateTime canceledAt)
    {
        var requested = MatchItems(products);

        requested.ForEach(line => line.Product.EnsureCanIncrease(line.Quantity));

        return requested
            .Select(line => line.Product.RestoreStockForOrder(Id, line.Quantity, canceledAt))
            .ToList();
    }

    private List<(Product Product, int Quantity)> MatchItems(IReadOnlyCollection<Product> products)
    {
        if (_items.Count == 0)
        {
            throw new InvalidOperationException($"O pedido {Id} foi carregado sem os itens.");
        }

        return _items.Select(item => (FindProduct(products, item.ProductId), item.Quantity)).ToList();
    }

    private void AddItem(OrderItem item)
    {
        _items.Add(item);
        TotalAmount = Money.EnsureTotal(TotalAmount + (item.Quantity * item.UnitPrice));
    }
}
