using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class OrderCancellationTests
{
    [Fact]
    public void Cancel_Pending_ChangesOnlyTheOrder()
    {
        var product = TestData.NewProduct(stock: 10);
        var order = TestData.PendingOrder(TestData.NewCustomer(), (product, 2));
        var before = Snapshot.Of(product);

        var movements = order.Cancel([product], TestData.Later);

        Assert.Empty(movements);
        Assert.Equal(OrderStatus.Canceled, order.Status);
        Assert.Equal(TestData.Later, order.CanceledAt);
        Assert.Null(order.ConfirmedAt);
        Assert.Equal(before, Snapshot.Of(product));
    }

    [Fact]
    public void Cancel_Confirmed_RestoresEachItemExactlyOnce()
    {
        var first = TestData.NewProduct(id: 1, stock: 10);
        var second = TestData.NewProduct(id: 2, stock: 3);
        var order = TestData.ConfirmedOrder(TestData.NewCustomer(), (first, 2), (second, 3)).WithId(15);

        var movements = order.Cancel([second, first], TestData.MuchLater);

        Assert.Equal(OrderStatus.Canceled, order.Status);
        Assert.Equal(TestData.Later, order.ConfirmedAt);
        Assert.Equal(TestData.MuchLater, order.CanceledAt);
        Assert.Equal(10, first.StockQuantity);
        Assert.Equal(3, second.StockQuantity);
        Assert.Null(first.UpdatedAt);
        Assert.Equal(
            [(1L, 15L, 2), (2L, 15L, 3)],
            movements.Select(movement => (movement.ProductId, movement.OrderId!.Value, movement.Quantity)));
        Assert.All(movements, movement =>
        {
            Assert.Equal(StockMovementType.OrderReversal, movement.Type);
            Assert.Null(movement.Reason);
            Assert.Equal(TestData.MuchLater, movement.CreatedAt);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cancel_AlreadyCanceled_IsRejectedWithoutNewReversal(bool wasConfirmed)
    {
        var product = TestData.NewProduct(stock: 10);
        var order = CreateOrder(wasConfirmed, TestData.NewCustomer(), product);
        order.Cancel([product], TestData.MuchLater);
        var before = Snapshot.Of(order, product);

        Rejection.BusinessRule(
            DomainErrorCodes.InvalidOrderState,
            () => order.Cancel([product], TestData.MuchLater.AddHours(1)));

        Assert.Equal(before, Snapshot.Of(order, product));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Cancel_InactiveCustomerAndProduct_IsAllowed(bool wasConfirmed, int expectedMovements)
    {
        var customer = TestData.NewCustomer();
        var product = TestData.NewProduct(stock: 10);
        var order = CreateOrder(wasConfirmed, customer, product);
        customer.ChangeStatus(false, TestData.Later);
        product.ChangeStatus(false, TestData.Later);

        var movements = order.Cancel([product], TestData.MuchLater);

        Assert.Equal(expectedMovements, movements.Count);
        Assert.Equal(OrderStatus.Canceled, order.Status);
        Assert.Equal(10, product.StockQuantity);
        Assert.False(customer.IsActive);
        Assert.False(product.IsActive);
    }

    [Fact]
    public void Cancel_ReversalAboveIntegerLimit_IsRejectedWithoutPartialChange()
    {
        var regular = TestData.NewProduct(id: 1, stock: 10);
        var full = TestData.NewProduct(id: 2, stock: 2);
        var order = TestData.ConfirmedOrder(TestData.NewCustomer(), (regular, 2), (full, 2));
        full.AddStock(int.MaxValue - 1, "Ajuste", TestData.Later);
        var before = Snapshot.Of(order, regular, full);

        Rejection.BusinessRule(
            DomainErrorCodes.StockLimitExceeded,
            () => order.Cancel([regular, full], TestData.MuchLater));

        Assert.Equal(before, Snapshot.Of(order, regular, full));
    }

    private static Order CreateOrder(bool confirmed, Customer customer, Product product) =>
        confirmed
            ? TestData.ConfirmedOrder(customer, (product, 2))
            : TestData.PendingOrder(customer, (product, 2));

    [Fact]
    public void Cancel_ConfirmedWithItemsNotLoaded_FailsInsteadOfCancelingWithoutReversal()
    {
        var customer = TestData.NewCustomer();
        var product = TestData.NewProduct(id: 1, stock: 10);
        var order = TestData.ConfirmedOrder(customer, (product, 2)).WithoutLoadedItems();

        Assert.Throws<InvalidOperationException>(() => order.Cancel([product], TestData.MuchLater));

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(8, product.StockQuantity);
    }
}
