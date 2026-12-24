using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class OrderConfirmationTests
{
    [Fact]
    public void Confirm_PendingWithEnoughStock_ConfirmsAndReturnsOneMovementPerItem()
    {
        var customer = TestData.NewCustomer();
        var first = TestData.NewProduct(id: 1, stock: 10);
        var second = TestData.NewProduct(id: 2, stock: 3);
        var order = TestData.PendingOrder(customer, (first, 2), (second, 3)).WithId(15);

        var movements = order.Confirm(customer, [second, first], TestData.Later);

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(TestData.Later, order.ConfirmedAt);
        Assert.Null(order.CanceledAt);
        Assert.Equal(8, first.StockQuantity);
        Assert.Equal(0, second.StockQuantity);
        Assert.Null(first.UpdatedAt);
        Assert.Equal(
            [(1L, 15L, 2), (2L, 15L, 3)],
            movements.Select(movement => (movement.ProductId, movement.OrderId!.Value, movement.Quantity)));
        Assert.All(movements, movement =>
        {
            Assert.Equal(StockMovementType.OrderOut, movement.Type);
            Assert.Null(movement.Reason);
            Assert.Equal(TestData.Later, movement.CreatedAt);
        });
    }

    [Fact]
    public void Confirm_OneItemWithoutStock_IsRejectedWithoutPartialChange()
    {
        var customer = TestData.NewCustomer();
        var available = TestData.NewProduct(id: 1, stock: 10);
        var missing = TestData.NewProduct(id: 2, stock: 1);
        var order = TestData.PendingOrder(customer, (available, 2), (missing, 2));
        var before = Snapshot.Of(order, customer, available, missing);

        Rejection.BusinessRule(
            DomainErrorCodes.InsufficientStock,
            () => order.Confirm(customer, [available, missing], TestData.Later));

        Assert.Equal(before, Snapshot.Of(order, customer, available, missing));
    }

    [Fact]
    public void Confirm_AlreadyConfirmed_IsRejectedWithoutNewDecrease()
    {
        var customer = TestData.NewCustomer();
        var product = TestData.NewProduct(stock: 10);
        var order = TestData.ConfirmedOrder(customer, (product, 2));
        var before = Snapshot.Of(order, product);

        Rejection.BusinessRule(
            DomainErrorCodes.InvalidOrderState,
            () => order.Confirm(customer, [product], TestData.MuchLater));

        Assert.Equal(before, Snapshot.Of(order, product));
    }

    [Fact]
    public void Confirm_CanceledWithInactiveCustomerAndNoStock_ReportsStateFirst()
    {
        var customer = TestData.NewCustomer();
        var product = TestData.NewProduct();
        var order = TestData.PendingOrder(customer, (product, 2));
        order.Cancel([product], TestData.Later);
        customer.ChangeStatus(false, TestData.Later);
        var before = Snapshot.Of(order, customer, product);

        Rejection.BusinessRule(
            DomainErrorCodes.InvalidOrderState,
            () => order.Confirm(customer, [product], TestData.MuchLater));

        Assert.Equal(before, Snapshot.Of(order, customer, product));
    }

    [Fact]
    public void Confirm_InactiveCustomerInactiveProductAndNoStock_ReportsCustomerFirst()
    {
        var customer = TestData.NewCustomer();
        var product = TestData.NewProduct();
        var order = TestData.PendingOrder(customer, (product, 2));
        customer.ChangeStatus(false, TestData.Later);
        product.ChangeStatus(false, TestData.Later);
        var before = Snapshot.Of(order, customer, product);

        Rejection.BusinessRule(
            DomainErrorCodes.CustomerInactive,
            () => order.Confirm(customer, [product], TestData.MuchLater));

        Assert.Equal(before, Snapshot.Of(order, customer, product));
    }

    [Fact]
    public void Confirm_InactiveProductWithStock_IsRejectedWithoutChange()
    {
        var customer = TestData.NewCustomer();
        var product = TestData.NewProduct(stock: 10);
        var order = TestData.PendingOrder(customer, (product, 2));
        product.ChangeStatus(false, TestData.Later);
        var before = Snapshot.Of(order, product);

        Rejection.BusinessRule(
            DomainErrorCodes.ProductInactive,
            () => order.Confirm(customer, [product], TestData.MuchLater));

        Assert.Equal(before, Snapshot.Of(order, product));
    }

    [Fact]
    public void Confirm_InactiveProductAfterItemWithoutStock_ReportsInactiveFirst()
    {
        var customer = TestData.NewCustomer();
        var withoutStock = TestData.NewProduct(id: 1);
        var inactive = TestData.NewProduct(id: 2);
        var order = TestData.PendingOrder(customer, (withoutStock, 1), (inactive, 1));
        inactive.ChangeStatus(false, TestData.Later);
        var before = Snapshot.Of(order, withoutStock, inactive);

        Rejection.BusinessRule(
            DomainErrorCodes.ProductInactive,
            () => order.Confirm(customer, [withoutStock, inactive], TestData.MuchLater));

        Assert.Equal(before, Snapshot.Of(order, withoutStock, inactive));
    }

    [Fact]
    public void Confirm_ItemsNotLoaded_FailsInsteadOfConfirmingWithoutStockChange()
    {
        var customer = TestData.NewCustomer();
        var product = TestData.NewProduct(id: 1, stock: 10);
        var order = TestData.PendingOrder(customer, (product, 2)).WithoutLoadedItems();

        Assert.Throws<InvalidOperationException>(() => order.Confirm(customer, [product], TestData.Later));

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(10, product.StockQuantity);
    }
}
