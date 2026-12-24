using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class OrderCreationTests
{
    private const decimal MaxAmount = 9999999999999999.99m;

    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    public void Create_SeveralItems_CalculatesExactTotalAsPending(string culture)
    {
        using var scope = new CultureScope(culture);
        var customer = TestData.NewCustomer(id: 9);
        var notebook = TestData.NewProduct(id: 1, unitPrice: 2500.00m);
        var cable = TestData.NewProduct(id: 2, unitPrice: 10.10m);

        var order = Order.Create(
            customer,
            [cable, notebook],
            [new OrderLine(1, 2), new OrderLine(2, 3)],
            TestData.CreatedAt);

        Assert.Equal(9, order.CustomerId);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(5030.30m, order.TotalAmount);
        Assert.Equal(TestData.CreatedAt, order.CreatedAt);
        Assert.Null(order.ConfirmedAt);
        Assert.Null(order.CanceledAt);
        Assert.Equal(
            [(1L, 2, 2500.00m), (2L, 3, 10.10m)],
            order.Items.Select(item => (item.ProductId, item.Quantity, item.UnitPrice)));
    }

    [Fact]
    public void Create_ProductWithoutStock_DoesNotReserveOrChangeStock()
    {
        var product = TestData.NewProduct();
        var before = Snapshot.Of(product);

        TestData.PendingOrder(TestData.NewCustomer(), (product, 5));

        Assert.Equal(before, Snapshot.Of(product));
    }

    [Fact]
    public void ChangeProductPrice_AfterOrderCreation_KeepsOrderAmounts()
    {
        var customer = TestData.NewCustomer();
        var product = TestData.NewProduct(stock: 5, unitPrice: 10.10m);
        var order = TestData.PendingOrder(customer, (product, 3));

        product.ChangeDetails(TestData.NewProductDetails(unitPrice: 99.99m), TestData.Later);
        order.Confirm(customer, [product], TestData.MuchLater);

        Assert.Equal(30.30m, order.TotalAmount);
        Assert.Equal(10.10m, Assert.Single(order.Items).UnitPrice);
    }

    [Fact]
    public void ValidateLines_WithoutItems_IsRejected()
    {
        Rejection.Validation("items", () => Order.ValidateLines([]));
    }

    [Fact]
    public void ValidateLines_ItemCount_IsLimitedToOneHundred()
    {
        Order.ValidateLines(Lines(1));
        Order.ValidateLines(Lines(100));

        Rejection.Validation("items", () => Order.ValidateLines(Lines(101)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void ValidateLines_NonPositiveQuantity_IsRejected(int quantity)
    {
        var exception = Rejection.Validation(
            "items",
            () => Order.ValidateLines([new OrderLine(1, 1), new OrderLine(27, quantity)]));

        Assert.Equal("A quantidade do produto 27 deve ser maior que zero.", exception.Message);
    }

    [Fact]
    public void ValidateLines_RepeatedProduct_IsRejected()
    {
        Rejection.Validation(
            "items",
            () => Order.ValidateLines([new OrderLine(1, 1), new OrderLine(2, 1), new OrderLine(1, 3)]));
    }

    [Fact]
    public void Create_InvalidLines_PrevailOverInactiveCustomer()
    {
        var customer = TestData.NewCustomer(isActive: false);
        var product = TestData.NewProduct();

        Rejection.Validation("items", () => Order.Create(customer, [product], [], TestData.CreatedAt));
        Rejection.Validation(
            "items",
            () => Order.Create(customer, [product], [new OrderLine(1, 0)], TestData.CreatedAt));
        Rejection.Validation(
            "items",
            () => Order.Create(
                customer,
                [product],
                [new OrderLine(1, 1), new OrderLine(1, 1)],
                TestData.CreatedAt));
    }

    [Fact]
    public void Create_InactiveCustomer_PrevailsOverInactiveProduct()
    {
        var customer = TestData.NewCustomer(isActive: false);
        var product = TestData.NewProduct(isActive: false);
        var before = Snapshot.Of(customer, product);

        Rejection.BusinessRule(
            DomainErrorCodes.CustomerInactive,
            () => TestData.PendingOrder(customer, (product, 1)));

        Assert.Equal(before, Snapshot.Of(customer, product));
    }

    [Fact]
    public void Create_ActiveAndInactiveProducts_IsRejectedEntirely()
    {
        var active = TestData.NewProduct(id: 1);
        var inactive = TestData.NewProduct(id: 2, isActive: false);

        Rejection.BusinessRule(
            DomainErrorCodes.ProductInactive,
            () => TestData.PendingOrder(TestData.NewCustomer(), (active, 1), (inactive, 1)));
    }

    [Fact]
    public void Create_InactiveProduct_PrevailsOverTotalOverflow()
    {
        var expensive = TestData.NewProduct(id: 1, unitPrice: MaxAmount);
        var inactive = TestData.NewProduct(id: 2, isActive: false);

        Rejection.BusinessRule(
            DomainErrorCodes.ProductInactive,
            () => TestData.PendingOrder(TestData.NewCustomer(), (expensive, 2), (inactive, 1)));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    public void Create_TotalAtTheLimit_IsAccepted(string culture)
    {
        using var scope = new CultureScope(culture);

        var single = TestData.PendingOrder(TestData.NewCustomer(), (TestData.NewProduct(unitPrice: MaxAmount), 1));
        var composed = TestData.PendingOrder(
            TestData.NewCustomer(),
            (TestData.NewProduct(id: 1, unitPrice: MaxAmount - 0.01m), 1),
            (TestData.NewProduct(id: 2, unitPrice: 0.01m), 1));

        Assert.Equal(MaxAmount, single.TotalAmount);
        Assert.Equal(MaxAmount, composed.TotalAmount);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    public void Create_TotalAboveTheLimit_IsRejected(string culture)
    {
        using var scope = new CultureScope(culture);
        var expensive = TestData.NewProduct(id: 1, unitPrice: MaxAmount);
        var cheap = TestData.NewProduct(id: 2, unitPrice: 0.01m);

        AssertTotalOverflow((expensive, 2));
        AssertTotalOverflow((expensive, int.MaxValue));
        AssertTotalOverflow((expensive, 1), (cheap, 1));
    }

    [Fact]
    public void Create_ProductMissingFromCollection_IsProgrammingError()
    {
        Assert.Throws<InvalidOperationException>(
            () => Order.Create(
                TestData.NewCustomer(),
                [TestData.NewProduct(id: 1)],
                [new OrderLine(2, 1)],
                TestData.CreatedAt));
    }

    private static void AssertTotalOverflow(params (Product Product, int Quantity)[] items)
    {
        var exception = Assert.Throws<DomainValidationException>(
            () => TestData.PendingOrder(TestData.NewCustomer(), items));

        Assert.Equal(DomainErrorCodes.OrderTotalOverflow, exception.Code);
        Assert.Equal("items", exception.Field);
    }

    private static List<OrderLine> Lines(int count) =>
        Enumerable.Range(1, count).Select(id => new OrderLine(id, 1)).ToList();
}
