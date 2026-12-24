using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class ProductTests
{
    [Fact]
    public void Create_ValidDetails_StartsActiveWithoutStock()
    {
        var product = Product.Create(TestData.NewProductDetails(), TestData.CreatedAt);

        Assert.Equal("NOTE-001", product.Sku);
        Assert.Equal("Notebook", product.Name);
        Assert.Equal("Notebook para uso administrativo", product.Description);
        Assert.Equal(2500.00m, product.UnitPrice);
        Assert.Equal(0, product.StockQuantity);
        Assert.True(product.IsActive);
        Assert.Equal(TestData.CreatedAt, product.CreatedAt);
        Assert.Null(product.UpdatedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangeDetails_AnyStatus_ReplacesDetailsAndPreservesTheRest(bool isActive)
    {
        var product = TestData.NewProduct(id: 7, stock: 5, isActive: isActive);

        product.ChangeDetails(
            TestData.NewProductDetails(sku: "mouse-001", name: "Mouse", description: null, unitPrice: 99.90m),
            TestData.Later);

        Assert.Equal("MOUSE-001", product.Sku);
        Assert.Equal("Mouse", product.Name);
        Assert.Null(product.Description);
        Assert.Equal(99.90m, product.UnitPrice);
        Assert.Equal(TestData.Later, product.UpdatedAt);
        Assert.Equal(7, product.Id);
        Assert.Equal(5, product.StockQuantity);
        Assert.Equal(isActive, product.IsActive);
        Assert.Equal(TestData.CreatedAt, product.CreatedAt);
    }

    [Fact]
    public void ChangeStatus_OppositeValue_ChangesOnlyStatusAndUpdatedAt()
    {
        var product = TestData.NewProduct(stock: 5);

        Assert.True(product.ChangeStatus(false, TestData.Later));

        Assert.False(product.IsActive);
        Assert.Equal(TestData.Later, product.UpdatedAt);
        Assert.Equal(5, product.StockQuantity);

        Assert.True(product.ChangeStatus(true, TestData.MuchLater));

        Assert.True(product.IsActive);
        Assert.Equal(TestData.MuchLater, product.UpdatedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangeStatus_CurrentValue_ChangesNothing(bool isActive)
    {
        var product = TestData.NewProduct(isActive: isActive);
        var before = Snapshot.Of(product);

        Assert.False(product.ChangeStatus(isActive, TestData.Later));

        Assert.Equal(before, Snapshot.Of(product));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddStock_ValidEntry_IncreasesBalanceAndReturnsMovement(bool isActive)
    {
        var product = TestData.NewProduct(id: 7, isActive: isActive);
        var updatedAt = product.UpdatedAt;

        var movement = product.AddStock(10, "  Estoque inicial  ", TestData.Later);

        Assert.Equal(10, product.StockQuantity);
        Assert.Equal(updatedAt, product.UpdatedAt);
        Assert.Equal(7, movement.ProductId);
        Assert.Null(movement.OrderId);
        Assert.Equal(StockMovementType.ManualIn, movement.Type);
        Assert.Equal(10, movement.Quantity);
        Assert.Equal("Estoque inicial", movement.Reason);
        Assert.Equal(TestData.Later, movement.CreatedAt);
    }

    [Fact]
    public void RemoveStock_UpToTheBalance_DecreasesToZero()
    {
        var product = TestData.NewProduct(id: 7, stock: 10);

        var first = product.RemoveStock(4, "Avaria", TestData.Later);

        Assert.Equal(6, product.StockQuantity);
        Assert.Equal(7, first.ProductId);
        Assert.Null(first.OrderId);
        Assert.Equal(StockMovementType.ManualOut, first.Type);
        Assert.Equal(4, first.Quantity);
        Assert.Equal("Avaria", first.Reason);
        Assert.Equal(TestData.Later, first.CreatedAt);

        product.RemoveStock(6, "Avaria", TestData.Later);

        Assert.Equal(0, product.StockQuantity);
        Assert.Null(product.UpdatedAt);
    }

    [Fact]
    public void RemoveStock_AboveTheBalance_IsRejectedWithoutChange()
    {
        var product = TestData.NewProduct(id: 7, stock: 10);
        var before = Snapshot.Of(product);

        var exception = Rejection.BusinessRule(
            DomainErrorCodes.InsufficientStock,
            () => product.RemoveStock(11, "Avaria", TestData.Later));

        Assert.Equal("Estoque insuficiente para o produto 7: disponível 10, solicitado 11.", exception.Message);
        Assert.Equal(before, Snapshot.Of(product));
    }

    [Fact]
    public void RemoveStock_InactiveProduct_IsRejectedWithoutChange()
    {
        var product = TestData.NewProduct(stock: 10, isActive: false);
        var before = Snapshot.Of(product);

        Rejection.BusinessRule(
            DomainErrorCodes.ProductInactive,
            () => product.RemoveStock(1, "Avaria", TestData.Later));

        Assert.Equal(before, Snapshot.Of(product));
    }

    [Fact]
    public void RemoveStock_InactiveProductWithoutBalance_ReportsInactiveFirst()
    {
        var product = TestData.NewProduct(isActive: false);

        Rejection.BusinessRule(
            DomainErrorCodes.ProductInactive,
            () => product.RemoveStock(1, "Avaria", TestData.Later));
    }

    [Fact]
    public void AddStock_ReachingIntegerLimit_IsAccepted()
    {
        var product = TestData.NewProduct(stock: int.MaxValue - 1);

        product.AddStock(1, "Ajuste", TestData.Later);

        Assert.Equal(int.MaxValue, product.StockQuantity);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void AddStock_AboveIntegerLimit_IsRejectedWithoutChange(int quantity)
    {
        var product = TestData.NewProduct(stock: int.MaxValue);
        var before = Snapshot.Of(product);

        Rejection.BusinessRule(
            DomainErrorCodes.StockLimitExceeded,
            () => product.AddStock(quantity, "Ajuste", TestData.Later));

        Assert.Equal(before, Snapshot.Of(product));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void ManualMovement_NonPositiveQuantity_IsRejectedWithoutChange(int quantity)
    {
        var product = TestData.NewProduct(stock: 10);
        var before = Snapshot.Of(product);

        Rejection.Validation("quantity", () => product.AddStock(quantity, "Ajuste", TestData.Later));
        Rejection.Validation("quantity", () => product.RemoveStock(quantity, "Ajuste", TestData.Later));

        Assert.Equal(before, Snapshot.Of(product));
    }

    [Fact]
    public void ManualMovement_InvalidReason_IsRejectedWithoutChange()
    {
        var product = TestData.NewProduct(stock: 10);
        var before = Snapshot.Of(product);

        foreach (var reason in new[] { null!, "", "   ", new string('r', 501) })
        {
            Rejection.Validation("reason", () => product.AddStock(1, reason, TestData.Later));
            Rejection.Validation("reason", () => product.RemoveStock(1, reason, TestData.Later));
        }

        Assert.Equal(before, Snapshot.Of(product));
    }

    [Fact]
    public void ManualMovement_InvalidReason_PrevailsOverBusinessRules()
    {
        var full = TestData.NewProduct(stock: int.MaxValue);
        var inactive = TestData.NewProduct(isActive: false);

        Rejection.Validation("reason", () => full.AddStock(1, " ", TestData.Later));
        Rejection.Validation("reason", () => inactive.RemoveStock(1, " ", TestData.Later));
    }
}
