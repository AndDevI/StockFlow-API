using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Services;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Application;

public sealed class ProductServiceTests
{
    private static readonly ProductInput ValidInput = new(" mouse-001 ", "Mouse", "Mouse sem fio", 99.90m);

    private readonly FakeDatabase _database = new();
    private readonly FakeProductStore _products;
    private readonly RecordingLogger<ProductService> _logger = new();
    private readonly ProductService _service;

    public ProductServiceTests()
    {
        _products = new FakeProductStore(_database);
        _service = new ProductService(_products, _database, new FixedTimeProvider(TestData.Later), _logger);
    }

    [Fact]
    public async Task CreateAsync_ValidInput_SavesOnceAndLogsEvent()
    {
        var result = await _service.CreateAsync(ValidInput, _database.Token);

        var product = Assert.Single(_database.Products);
        Assert.Equal(
            new ProductDto(product.Id, "MOUSE-001", "Mouse", "Mouse sem fio", 99.90m, 0, true, TestData.Later, null),
            result);
        Assert.Equal(DateTimeKind.Utc, result.CreatedAt.Kind);
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(1001, "ProductCreated", ("ProductId", product.Id));
    }

    [Fact]
    public async Task CreateAsync_InvalidInput_WritesNothing()
    {
        var exception = await Assert.ThrowsAsync<DomainValidationException>(
            () => _service.CreateAsync(ValidInput with { UnitPrice = 10.001m }, _database.Token));

        Assert.Equal("unitPrice", exception.Field);
        AssertRejected();
    }

    [Fact]
    public async Task CreateAsync_SaveFailure_PropagatesWithoutLoggingEvent()
    {
        _database.SaveFailure = new ConflictException(ApplicationErrorCodes.DuplicateSku, "SKU já cadastrado.");

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => _service.CreateAsync(ValidInput, _database.Token));

        Assert.Equal("duplicate_sku", exception.Code);
        Assert.Equal(1, _database.SaveCount);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task UpdateAsync_ExistingProduct_SavesOnceAndLogsEvent()
    {
        _database.Products.Add(TestData.NewProduct(id: 7, stock: 5));

        var result = await _service.UpdateAsync(7, ValidInput, _database.Token);

        Assert.Equal(
            new ProductDto(
                7, "MOUSE-001", "Mouse", "Mouse sem fio", 99.90m, 5, true, TestData.CreatedAt, TestData.Later),
            result);
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(1002, "ProductUpdated", ("ProductId", 7L));
    }

    [Fact]
    public async Task UpdateAsync_InvalidInputAndMissingProduct_ReportsValidationBeforeQuerying()
    {
        var exception = await Assert.ThrowsAsync<DomainValidationException>(
            () => _service.UpdateAsync(999, ValidInput with { Sku = "A B" }, _database.Token));

        Assert.Equal("sku", exception.Field);
        Assert.Equal(0, _database.QueryCount);
        AssertRejected();
    }

    [Fact]
    public async Task UpdateAsync_InvalidInput_KeepsExistingProduct()
    {
        var product = TestData.NewProduct(id: 7, stock: 5);
        _database.Products.Add(product);
        var before = Snapshot.Of(product);

        await Assert.ThrowsAsync<DomainValidationException>(
            () => _service.UpdateAsync(7, ValidInput with { UnitPrice = 0m }, _database.Token));

        Assert.Equal(before, Snapshot.Of(product));
        AssertRejected();
    }

    [Fact]
    public async Task UpdateAsync_MissingProduct_IsNotFound()
    {
        await AssertNotFoundAsync(() => _service.UpdateAsync(999, ValidInput, _database.Token));
    }

    [Fact]
    public async Task ChangeStatusAsync_OppositeValue_SavesOnceAndLogsEvent()
    {
        _database.Products.Add(TestData.NewProduct(id: 7));

        var result = await _service.ChangeStatusAsync(7, false, _database.Token);

        Assert.False(result.IsActive);
        Assert.Equal(TestData.Later, result.UpdatedAt);
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(1003, "ProductStatusChanged", ("ProductId", 7L), ("IsActive", false));
    }

    [Fact]
    public async Task ChangeStatusAsync_CurrentValue_ReturnsProductWithoutSaving()
    {
        _database.Products.Add(TestData.NewProduct(id: 7));

        var result = await _service.ChangeStatusAsync(7, true, _database.Token);

        Assert.True(result.IsActive);
        Assert.Null(result.UpdatedAt);
        AssertRejected();
    }

    [Fact]
    public async Task ChangeStatusAsync_MissingProduct_IsNotFound()
    {
        await AssertNotFoundAsync(() => _service.ChangeStatusAsync(999, true, _database.Token));
    }

    [Fact]
    public async Task GetByIdAsync_ExistingProduct_PassesTheIdAndTheToken()
    {
        var product = TestData.NewProduct(id: 7, stock: 5, isActive: false);
        _database.Products.Add(product);

        Assert.Equal(ProductDto.FromEntity(product), await _service.GetByIdAsync(7, _database.Token));
    }

    [Fact]
    public async Task GetByIdAsync_MissingProduct_IsNotFound()
    {
        await AssertNotFoundAsync(() => _service.GetByIdAsync(999, _database.Token));
    }

    [Fact]
    public async Task ListAsync_WithSku_NormalizesOnlyTheSku()
    {
        var result = await _service.ListAsync(
            new ProductFilter("note", " note-001 ", true),
            new PageRequest(2, 30),
            _database.Token);

        Assert.Same(_products.Page, result);
        Assert.Equal(new ProductFilter("note", "NOTE-001", true), _products.ReceivedFilter);
    }

    [Fact]
    public async Task ListAsync_WithoutSku_KeepsFilter()
    {
        await _service.ListAsync(new ProductFilter(null, null, null), new PageRequest(2, 30), _database.Token);

        Assert.Equal(new ProductFilter(null, null, null), _products.ReceivedFilter);
    }

    private async Task AssertNotFoundAsync(Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(action);

        Assert.Equal("product_not_found", exception.Code);
        Assert.Equal("Produto 999 não encontrado.", exception.Message);
        AssertRejected();
    }

    private void AssertRejected()
    {
        _database.AssertNothingWritten();
        Assert.Empty(_logger.Entries);
    }
}
