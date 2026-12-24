using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Services;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Application;

public sealed class StockMovementServiceTests
{
    private const string Reason = "Motivo-Marcador";

    private readonly FakeDatabase _database = new();
    private readonly FakeStockMovementStore _movements;
    private readonly RecordingLogger<StockMovementService> _logger = new();
    private readonly StockMovementService _service;

    public StockMovementServiceTests()
    {
        _movements = new FakeStockMovementStore(_database);
        _service = new StockMovementService(
            _movements,
            new FakeProductStore(_database),
            _database,
            new FixedTimeProvider(TestData.Later),
            _logger);
    }

    [Theory]
    [InlineData(StockMovementType.ManualIn, true, 14)]
    [InlineData(StockMovementType.ManualIn, false, 14)]
    [InlineData(StockMovementType.ManualOut, true, 6)]
    public async Task CreateAsync_ValidInput_SavesBalanceAndMovementOnce(
        StockMovementType type,
        bool isActive,
        int expectedStock)
    {
        var product = AddProduct(stock: 10, isActive: isActive);

        var result = await CreateAsync(type, 4);

        var movement = Assert.Single(_database.Movements);
        Assert.Equal(new StockMovementDto(movement.Id, 7, null, type, 4, Reason, TestData.Later), result);
        Assert.Equal(expectedStock, product.StockQuantity);
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(
            1301,
            "StockMovementRegistered",
            ("MovementId", movement.Id),
            ("ProductId", 7L),
            ("Type", type),
            ("Quantity", 4),
            ("StockQuantity", expectedStock));
        Assert.DoesNotContain(Reason, Assert.Single(_logger.Entries).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(StockMovementType.OrderOut, 1, Reason, "type")]
    [InlineData(StockMovementType.OrderReversal, 1, Reason, "type")]
    [InlineData(StockMovementType.ManualIn, 0, Reason, "quantity")]
    [InlineData(StockMovementType.ManualOut, -1, Reason, "quantity")]
    [InlineData(StockMovementType.ManualIn, 1, " ", "reason")]
    public async Task CreateAsync_InvalidInputAndMissingProduct_ReportsValidationBeforeQuerying(
        StockMovementType type,
        int quantity,
        string reason,
        string field)
    {
        var exception = await Assert.ThrowsAsync<DomainValidationException>(
            () => CreateAsync(type, quantity, reason, productId: 999));

        Assert.Equal("validation_error", exception.Code);
        Assert.Equal(field, exception.Field);
        Assert.Equal(0, _database.QueryCount);
        AssertRejected();
    }

    [Fact]
    public async Task CreateAsync_MissingProduct_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => CreateAsync(StockMovementType.ManualIn, 1, productId: 999));

        Assert.Equal("product_not_found", exception.Code);
        AssertRejected();
    }

    [Theory]
    [InlineData(StockMovementType.ManualOut, 10, true, 11, "insufficient_stock")]
    [InlineData(StockMovementType.ManualOut, 10, false, 1, "product_inactive")]
    [InlineData(StockMovementType.ManualOut, 0, false, 1, "product_inactive")]
    [InlineData(StockMovementType.ManualIn, int.MaxValue, true, 1, "stock_limit_exceeded")]
    public async Task CreateAsync_BusinessRuleViolation_ChangesNothing(
        StockMovementType type,
        int stock,
        bool isActive,
        int quantity,
        string code)
    {
        var product = AddProduct(stock, isActive);
        var before = Snapshot.Of(product);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => CreateAsync(type, quantity));

        Assert.Equal(code, exception.Code);
        Assert.Equal(before, Snapshot.Of(product));
        AssertRejected();
    }

    [Fact]
    public async Task CreateAsync_SaveFailure_PropagatesWithoutLoggingEvent()
    {
        AddProduct(stock: 10);
        _database.SaveFailure = new ConcurrencyConflictException();

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => CreateAsync(StockMovementType.ManualOut, 1));

        Assert.Equal(1, _database.SaveCount);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingMovement_PassesTheIdAndTheToken()
    {
        AddProduct();
        var created = await CreateAsync(StockMovementType.ManualIn, 4);

        Assert.Equal(created, await _service.GetByIdAsync(created.Id, _database.Token));
    }

    [Fact]
    public async Task GetByIdAsync_MissingMovement_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.GetByIdAsync(999, _database.Token));

        Assert.Equal("stock_movement_not_found", exception.Code);
        Assert.Equal("Movimento de estoque 999 não encontrado.", exception.Message);
    }

    [Fact]
    public async Task ListAsync_AnyFilter_IsForwarded()
    {
        var filter = new StockMovementFilter(7, StockMovementType.OrderReversal, TestData.CreatedAt, TestData.Later);

        var result = await _service.ListAsync(filter, new PageRequest(2, 30), _database.Token);

        Assert.Same(_movements.Page, result);
        Assert.Equal(filter, _movements.ReceivedFilter);
    }

    private Task<StockMovementDto> CreateAsync(
        StockMovementType type,
        int quantity,
        string reason = Reason,
        long productId = 7) =>
        _service.CreateAsync(new CreateStockMovementInput(productId, type, quantity, reason), _database.Token);

    private Product AddProduct(int stock = 0, bool isActive = true)
    {
        var product = TestData.NewProduct(id: 7, stock: stock, isActive: isActive);
        _database.Products.Add(product);

        return product;
    }

    private void AssertRejected()
    {
        _database.AssertNothingWritten();
        Assert.Empty(_logger.Entries);
    }
}
