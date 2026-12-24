using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Resources;

public sealed class OrderCancellationTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private static readonly DateTime CanceledAt = ManualClock.Start.AddHours(1);

    [Fact]
    public async Task Cancel_Confirmed_RestoresEachBalanceOnce()
    {
        var customer = await Client.CreateCustomerAsync();
        var notebook = await Client.CreateProductAsync(stock: 10);
        var mouse = await Client.CreateProductAsync(stock: 3);
        var order = await Client.CreateConfirmedOrderAsync(customer.Id, (notebook.Id, 2), (mouse.Id, 3));

        Api.Clock.Now = CanceledAt;

        var canceled = (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>();

        Assert.Equivalent(order with { Status = "canceled", CanceledAt = CanceledAt }, canceled, strict: true);
        Assert.Equivalent(canceled, await Client.GetOrderAsync(order.Id), strict: true);
        Assert.Equal(
            new OrderRow("Canceled", order.TotalAmount, ManualClock.Start, CanceledAt),
            await Database.OrderAsync(order.Id));
        Assert.Equal(10, await Database.StockOfAsync(notebook.Id));
        Assert.Equal(3, await Database.StockOfAsync(mouse.Id));
        Assert.Equal(
            [
                new MovementRow(notebook.Id, "OrderOut", 2, null),
                new MovementRow(notebook.Id, "OrderReversal", 2, null),
                new MovementRow(mouse.Id, "OrderOut", 3, null),
                new MovementRow(mouse.Id, "OrderReversal", 3, null)
            ],
            (await Database.MovementsOfOrderAsync(order.Id))
                .OrderBy(movement => movement.ProductId)
                .ThenBy(movement => movement.Type, StringComparer.Ordinal));
        await AssertRejectedAsync(409, "invalid_order_state", () => Client.CancelAsync(order.Id));
    }

    [Fact]
    public async Task Cancel_Pending_ChangesOnlyTheOrder()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(stock: 10);
        var order = await Client.CreateOrderAsync(customer.Id, (product.Id, 2));

        Api.Clock.Now = CanceledAt;

        var canceled = (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>();

        Assert.Equivalent(order with { Status = "canceled", CanceledAt = CanceledAt }, canceled, strict: true);
        Assert.Equal(product, await Client.GetProductAsync(product.Id));
        Assert.Empty(await Database.MovementsOfOrderAsync(order.Id));
        await AssertRejectedAsync(409, "invalid_order_state", () => Client.CancelAsync(order.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancel_InactiveCustomerAndProduct_IsAllowedAndKeepsThemInactive(bool wasConfirmed)
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(stock: 5);
        var order = wasConfirmed
            ? await Client.CreateConfirmedOrderAsync(customer.Id, (product.Id, 2))
            : await Client.CreateOrderAsync(customer.Id, (product.Id, 2));

        await Client.ChangeCustomerStatusAsync(customer.Id, false);
        await Client.ChangeProductStatusAsync(product.Id, false);

        Assert.Equal("canceled", (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>().Status);
        Assert.Equal(5, await Database.StockOfAsync(product.Id));
        Assert.Equal(wasConfirmed ? 2 : 0, (await Database.MovementsOfOrderAsync(order.Id)).Count);
        Assert.False((await Client.GetProductAsync(product.Id)).IsActive);
        Assert.False((await Client.GetCustomerAsync(customer.Id)).IsActive);
    }

    [Fact]
    public async Task Cancel_ReversalAboveTheIntegerLimit_IsConflictWithoutEffect()
    {
        var customer = await Client.CreateCustomerAsync();
        var first = await Client.CreateProductAsync(stock: 1);
        var full = await Client.CreateProductAsync(stock: 1);
        var order = await Client.CreateConfirmedOrderAsync(customer.Id, (first.Id, 1), (full.Id, 1));

        await Client.AddStockAsync(full.Id, int.MaxValue);
        await AssertRejectedAsync(409, "stock_limit_exceeded", () => Client.CancelAsync(order.Id));

        Assert.Equal("Confirmed", (await Database.OrderAsync(order.Id)).Status);
        Assert.Equal(0, await Database.StockOfAsync(first.Id));
    }
}
