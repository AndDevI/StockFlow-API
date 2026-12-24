using StockFlow.Domain.Entities;

namespace StockFlow.UnitTests.Support;

internal static class TestData
{
    public static readonly DateTime CreatedAt = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    public static readonly DateTime Later = CreatedAt.AddHours(1);

    public static readonly DateTime MuchLater = CreatedAt.AddHours(2);

    public static ProductDetails NewProductDetails(
        string? sku = "NOTE-001",
        string? name = "Notebook",
        string? description = "Notebook para uso administrativo",
        decimal unitPrice = 2500.00m) =>
        ProductDetails.Create(sku, name, description, unitPrice);

    public static CustomerDetails NewCustomerDetails(
        string? name = "Cliente Fictício",
        string? email = "cliente@example.com",
        string? zipCode = null,
        string? street = null,
        string? number = null,
        string? city = null,
        string? state = null) =>
        CustomerDetails.Create(
            name: name,
            email: email,
            zipCode: zipCode,
            street: street,
            number: number,
            city: city,
            state: state);

    public static Product NewProduct(long id = 1, int stock = 0, decimal unitPrice = 10.00m, bool isActive = true)
    {
        var product = Product
            .Create(NewProductDetails(sku: $"SKU-{id}", unitPrice: unitPrice), CreatedAt)
            .WithId(id);

        if (stock > 0)
        {
            product.AddStock(stock, "Estoque inicial", CreatedAt);
        }

        if (!isActive)
        {
            product.ChangeStatus(false, CreatedAt);
        }

        return product;
    }

    public static Customer NewCustomer(long id = 1, bool isActive = true)
    {
        var customer = Customer
            .Create(NewCustomerDetails(email: $"cliente{id}@example.com"), CreatedAt)
            .WithId(id);

        if (!isActive)
        {
            customer.ChangeStatus(false, CreatedAt);
        }

        return customer;
    }

    public static Order PendingOrder(Customer customer, params (Product Product, int Quantity)[] items) =>
        Order
            .Create(
                customer,
                items.Select(item => item.Product).ToList(),
                items.Select(item => new OrderLine(item.Product.Id, item.Quantity)).ToList(),
                CreatedAt)
            .WithId(1);

    public static Order ConfirmedOrder(Customer customer, params (Product Product, int Quantity)[] items)
    {
        var order = PendingOrder(customer, items);

        order.Confirm(customer, items.Select(item => item.Product).ToList(), Later);

        return order;
    }
}
