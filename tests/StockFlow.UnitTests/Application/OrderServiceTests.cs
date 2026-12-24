using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Services;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Application;

public sealed class OrderServiceTests
{
    private readonly FakeDatabase _database = new();
    private readonly FakeOrderStore _orders;
    private readonly RecordingLogger<OrderService> _logger = new();
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        _orders = new FakeOrderStore(_database);
        _service = new OrderService(
            _orders,
            new FakeCustomerStore(_database),
            new FakeProductStore(_database),
            new FakeStockMovementStore(_database),
            _database,
            new FixedTimeProvider(TestData.MuchLater),
            _logger);
    }

    [Fact]
    public async Task CreateAsync_ValidInput_SavesOnceAndLogsEvent()
    {
        var customer = AddCustomer();
        var notebook = AddProduct(id: 1, unitPrice: 2500.00m);
        var cable = AddProduct(id: 2, unitPrice: 10.10m);
        var before = Snapshot.Of(customer, notebook, cable);

        var result = await CreateAsync(1, (1, 2), (2, 3));

        var order = Assert.Single(_database.Orders);
        Assert.Equal(order.Id, result.Id);
        Assert.Equal(1, result.CustomerId);
        Assert.Equal(OrderStatus.Pending, result.Status);
        Assert.Equal(5030.30m, result.TotalAmount);
        Assert.Equal(TestData.MuchLater, result.CreatedAt);
        Assert.Null(result.ConfirmedAt);
        Assert.Null(result.CanceledAt);
        Assert.Equal([new OrderItemDto(1, 2, 2500.00m), new OrderItemDto(2, 3, 10.10m)], result.Items);
        Assert.Empty(_database.Movements);
        Assert.Equal(before, Snapshot.Of(customer, notebook, cable));
        Assert.Equal(2, _database.QueryCount);
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(
            1201,
            "OrderCreated",
            ("OrderId", order.Id),
            ("CustomerId", 1L),
            ("ItemCount", 2),
            ("TotalAmount", 5030.30m));
    }

    [Fact]
    public async Task CreateAsync_InvalidLinesAndMissingCustomer_ReportsValidationBeforeQuerying()
    {
        var tooMany = Enumerable.Range(1, 101).Select(id => ((long)id, 1)).ToArray();

        await AssertValidationAsync("items", () => CreateAsync(999));
        await AssertValidationAsync("items", () => CreateAsync(999, tooMany));
        await AssertValidationAsync("items", () => CreateAsync(999, (1, 1), (1, 1)));
        await AssertValidationAsync("items", () => CreateAsync(999, (1, 0)));

        Assert.Equal(0, _database.QueryCount);
    }

    [Fact]
    public async Task CreateAsync_MissingCustomerAndProduct_ReportsCustomerFirst()
    {
        await AssertNotFoundAsync("customer_not_found", "Cliente 999 não encontrado.", () => CreateAsync(999, (999, 1)));
    }

    [Fact]
    public async Task CreateAsync_InactiveCustomerAndMissingProduct_ReportsProductNotFoundFirst()
    {
        AddCustomer(isActive: false);
        AddProduct(id: 1, isActive: false);

        await AssertNotFoundAsync(
            "product_not_found",
            "Produto 999 não encontrado.",
            () => CreateAsync(1, (1, 1), (999, 1)));
    }

    [Fact]
    public async Task CreateAsync_InactiveCustomer_WritesNothing()
    {
        AddCustomer(isActive: false);
        AddProduct(isActive: false);

        await AssertBusinessRuleAsync(DomainErrorCodes.CustomerInactive, () => CreateAsync(1, (1, 1)));
    }

    [Fact]
    public async Task CreateAsync_InactiveProduct_WritesNothing()
    {
        AddCustomer();
        AddProduct(id: 1);
        AddProduct(id: 2, isActive: false);

        await AssertBusinessRuleAsync(DomainErrorCodes.ProductInactive, () => CreateAsync(1, (1, 1), (2, 1)));
    }

    [Fact]
    public async Task CreateAsync_TotalOverflow_WritesNothing()
    {
        AddCustomer();
        AddProduct(unitPrice: 9999999999999999.99m);

        var exception = await Assert.ThrowsAsync<DomainValidationException>(() => CreateAsync(1, (1, 2)));

        Assert.Equal("order_total_overflow", exception.Code);
        AssertRejected();
    }

    [Fact]
    public async Task ConfirmAsync_PendingOrder_SavesOrderStockAndMovementsOnce()
    {
        var customer = AddCustomer();
        var first = AddProduct(id: 1, stock: 10);
        var second = AddProduct(id: 2, stock: 3);
        AddOrder(TestData.PendingOrder(customer, (first, 2), (second, 3)));

        var result = await _service.ConfirmAsync(1, _database.Token);

        Assert.Equal(OrderStatus.Confirmed, result.Status);
        Assert.Equal(TestData.MuchLater, result.ConfirmedAt);
        Assert.Equal(8, first.StockQuantity);
        Assert.Equal(0, second.StockQuantity);
        Assert.Equal(
            [(1L, 1L, StockMovementType.OrderOut, 2), (2L, 1L, StockMovementType.OrderOut, 3)],
            PersistedMovements());
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(
            1202,
            "OrderConfirmed",
            ("OrderId", 1L),
            ("ItemCount", 2),
            ("TotalAmount", 50.00m));
    }

    [Fact]
    public async Task ConfirmAsync_MissingOrder_IsNotFound()
    {
        await AssertNotFoundAsync(
            "order_not_found",
            "Pedido 999 não encontrado.",
            () => _service.ConfirmAsync(999, _database.Token));
    }

    [Fact]
    public async Task ConfirmAsync_OneItemWithoutStock_ChangesNothing()
    {
        var customer = AddCustomer();
        var available = AddProduct(id: 1, stock: 10);
        var missing = AddProduct(id: 2, stock: 1);
        AddOrder(TestData.PendingOrder(customer, (available, 2), (missing, 2)));

        await AssertBusinessRuleAsync(
            DomainErrorCodes.InsufficientStock,
            () => _service.ConfirmAsync(1, _database.Token));
    }

    [Fact]
    public async Task ConfirmAsync_AlreadyConfirmed_ChangesNothing()
    {
        var product = AddProduct(stock: 10);
        AddOrder(TestData.ConfirmedOrder(AddCustomer(), (product, 2)));

        await AssertBusinessRuleAsync(
            DomainErrorCodes.InvalidOrderState,
            () => _service.ConfirmAsync(1, _database.Token));
    }

    [Fact]
    public async Task ConfirmAsync_CanceledWithInactiveCustomerAndNoStock_ReportsStateFirst()
    {
        var customer = AddCustomer();
        var product = AddProduct();
        var order = AddOrder(TestData.PendingOrder(customer, (product, 2)));
        order.Cancel([product], TestData.Later);
        customer.ChangeStatus(false, TestData.Later);

        await AssertBusinessRuleAsync(
            DomainErrorCodes.InvalidOrderState,
            () => _service.ConfirmAsync(1, _database.Token));
    }

    [Fact]
    public async Task ConfirmAsync_InactiveCustomerInactiveProductAndNoStock_ReportsCustomerFirst()
    {
        var customer = AddCustomer();
        var product = AddProduct();
        AddOrder(TestData.PendingOrder(customer, (product, 2)));
        customer.ChangeStatus(false, TestData.Later);
        product.ChangeStatus(false, TestData.Later);

        await AssertBusinessRuleAsync(
            DomainErrorCodes.CustomerInactive,
            () => _service.ConfirmAsync(1, _database.Token));
    }

    [Fact]
    public async Task ConfirmAsync_InactiveProductAndNoStock_ReportsProductFirst()
    {
        var product = AddProduct();
        AddOrder(TestData.PendingOrder(AddCustomer(), (product, 2)));
        product.ChangeStatus(false, TestData.Later);

        await AssertBusinessRuleAsync(
            DomainErrorCodes.ProductInactive,
            () => _service.ConfirmAsync(1, _database.Token));
    }

    [Fact]
    public async Task ConfirmAsync_ConcurrencyConflict_PropagatesWithoutRetryOrEvent()
    {
        var product = AddProduct(stock: 10);
        AddOrder(TestData.PendingOrder(AddCustomer(), (product, 2)));
        _database.SaveFailure = new ConcurrencyConflictException();

        var exception = await Assert.ThrowsAsync<ConcurrencyConflictException>(
            () => _service.ConfirmAsync(1, _database.Token));

        Assert.Equal("concurrency_conflict", exception.Code);
        Assert.Equal(1, _database.SaveCount);
        Assert.Empty(_database.Movements);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task CancelAsync_PendingOrder_SavesOnlyTheOrder()
    {
        var product = AddProduct(stock: 10);
        AddOrder(TestData.PendingOrder(AddCustomer(), (product, 2)));
        var before = Snapshot.Of(product);

        var result = await _service.CancelAsync(1, _database.Token);

        Assert.Equal(OrderStatus.Canceled, result.Status);
        Assert.Equal(TestData.MuchLater, result.CanceledAt);
        Assert.Null(result.ConfirmedAt);
        Assert.Equal(before, Snapshot.Of(product));
        Assert.Empty(_database.Movements);
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(
            1203,
            "OrderCanceled",
            ("OrderId", 1L),
            ("PreviousStatus", OrderStatus.Pending),
            ("ReversedItemCount", 0));
    }

    [Fact]
    public async Task CancelAsync_ConfirmedOrder_SavesOneReversalPerItemOnce()
    {
        var first = AddProduct(id: 1, stock: 10);
        var second = AddProduct(id: 2, stock: 3);
        AddOrder(TestData.ConfirmedOrder(AddCustomer(), (first, 2), (second, 3)));

        var result = await _service.CancelAsync(1, _database.Token);

        Assert.Equal(OrderStatus.Canceled, result.Status);
        Assert.Equal(TestData.Later, result.ConfirmedAt);
        Assert.Equal(10, first.StockQuantity);
        Assert.Equal(3, second.StockQuantity);
        Assert.Equal(
            [(1L, 1L, StockMovementType.OrderReversal, 2), (2L, 1L, StockMovementType.OrderReversal, 3)],
            PersistedMovements());
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(
            1203,
            "OrderCanceled",
            ("OrderId", 1L),
            ("PreviousStatus", OrderStatus.Confirmed),
            ("ReversedItemCount", 2));
    }

    [Fact]
    public async Task CancelAsync_AlreadyCanceled_ChangesNothing()
    {
        var product = AddProduct(stock: 10);
        var order = AddOrder(TestData.ConfirmedOrder(AddCustomer(), (product, 2)));
        order.Cancel([product], TestData.Later);

        await AssertBusinessRuleAsync(
            DomainErrorCodes.InvalidOrderState,
            () => _service.CancelAsync(1, _database.Token));
    }

    [Fact]
    public async Task CancelAsync_ReversalAboveIntegerLimit_ChangesNothing()
    {
        var product = AddProduct(stock: 2);
        AddOrder(TestData.ConfirmedOrder(AddCustomer(), (product, 2)));
        product.AddStock(int.MaxValue, "Ajuste", TestData.Later);

        await AssertBusinessRuleAsync(
            DomainErrorCodes.StockLimitExceeded,
            () => _service.CancelAsync(1, _database.Token));
    }

    [Fact]
    public async Task CancelAsync_MissingOrder_IsNotFound()
    {
        await AssertNotFoundAsync(
            "order_not_found",
            "Pedido 999 não encontrado.",
            () => _service.CancelAsync(999, _database.Token));
    }

    [Fact]
    public async Task CreateConfirmAndCancel_FullFlow_LogsOneEventPerOperation()
    {
        AddCustomer();
        var product = AddProduct(stock: 10);

        var created = await CreateAsync(1, (1, 2));
        await _service.ConfirmAsync(created.Id, _database.Token);
        await _service.CancelAsync(created.Id, _database.Token);

        Assert.Equal(10, product.StockQuantity);
        Assert.Equal(3, _database.SaveCount);
        Assert.Equal(
            ["OrderCreated", "OrderConfirmed", "OrderCanceled"],
            _logger.Entries.Select(entry => entry.EventId.Name));
    }

    [Fact]
    public async Task GetByIdAsync_ExistingOrder_ReturnsItemsOrderedById()
    {
        var order = AddOrder(TestData.PendingOrder(
            AddCustomer(),
            (AddProduct(id: 1), 2),
            (AddProduct(id: 2), 3)));
        order.Items.First().WithId(20);
        order.Items.Last().WithId(10);

        var result = await _service.GetByIdAsync(1, _database.Token);

        Assert.Equal([2L, 1L], result.Items.Select(item => item.ProductId));
    }

    [Fact]
    public async Task GetByIdAsync_MissingOrder_IsNotFound()
    {
        await AssertNotFoundAsync(
            "order_not_found",
            "Pedido 999 não encontrado.",
            () => _service.GetByIdAsync(999, _database.Token));
    }

    [Fact]
    public async Task ListAsync_AnyFilter_IsForwarded()
    {
        var filter = new OrderFilter(1, OrderStatus.Confirmed, TestData.CreatedAt, TestData.Later);

        var result = await _service.ListAsync(filter, new PageRequest(2, 30), _database.Token);

        Assert.Same(_orders.Page, result);
        Assert.Equal(filter, _orders.ReceivedFilter);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ListByCustomerAsync_ExistingCustomer_FiltersOnlyByCustomer(bool isActive)
    {
        AddCustomer(isActive: isActive);

        var result = await _service.ListByCustomerAsync(1, new PageRequest(2, 30), _database.Token);

        Assert.Same(_orders.Page, result);
        Assert.Equal(new OrderFilter(1, null, null, null), _orders.ReceivedFilter);
    }

    [Fact]
    public async Task ListByCustomerAsync_MissingCustomer_IsNotFound()
    {
        await AssertNotFoundAsync(
            "customer_not_found",
            "Cliente 999 não encontrado.",
            () => _service.ListByCustomerAsync(999, new PageRequest(2, 30), _database.Token));

        Assert.Null(_orders.ReceivedFilter);
    }

    private Task<OrderDto> CreateAsync(long customerId, params (long ProductId, int Quantity)[] items) =>
        _service.CreateAsync(
            new CreateOrderInput(
                customerId,
                items.Select(item => new CreateOrderItemInput(item.ProductId, item.Quantity)).ToList()),
            _database.Token);

    private Customer AddCustomer(bool isActive = true)
    {
        var customer = TestData.NewCustomer(isActive: isActive);
        _database.Customers.Add(customer);

        return customer;
    }

    private Product AddProduct(long id = 1, int stock = 0, decimal unitPrice = 10.00m, bool isActive = true)
    {
        var product = TestData.NewProduct(id, stock, unitPrice, isActive);
        _database.Products.Add(product);

        return product;
    }

    private Order AddOrder(Order order)
    {
        _database.Orders.Add(order);

        return order;
    }

    private IEnumerable<(long ProductId, long? OrderId, StockMovementType Type, int Quantity)> PersistedMovements() =>
        _database.Movements.Select(movement =>
            (movement.ProductId, movement.OrderId, movement.Type, movement.Quantity));

    private async Task AssertValidationAsync(string field, Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<DomainValidationException>(action);

        Assert.Equal("validation_error", exception.Code);
        Assert.Equal(field, exception.Field);
        AssertRejected();
    }

    private async Task AssertNotFoundAsync(string code, string message, Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(action);

        Assert.Equal(code, exception.Code);
        Assert.Equal(message, exception.Message);
        AssertRejected();
    }

    private async Task AssertBusinessRuleAsync(string code, Func<Task> action)
    {
        var before = DatabaseState();

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(action);

        Assert.Equal(code, exception.Code);
        Assert.Equal(before, DatabaseState());
        AssertRejected();
    }

    private string DatabaseState() =>
        Snapshot.Of(_database.Orders, _database.Customers, _database.Products, _database.Movements);

    private void AssertRejected()
    {
        _database.AssertNothingWritten();
        Assert.Empty(_logger.Entries);
    }
}
