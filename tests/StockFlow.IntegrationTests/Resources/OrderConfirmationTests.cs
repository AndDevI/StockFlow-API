using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Resources;

public sealed class OrderConfirmationTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private static readonly DateTime ConfirmedAt = ManualClock.Start.AddHours(1);

    [Fact]
    public async Task Confirm_TwoProducts_DecreasesEachBalanceAndRecordsOneMovementPerItem()
    {
        var customer = await Client.CreateCustomerAsync();
        var notebook = await Client.CreateProductAsync(stock: 10);
        var mouse = await Client.CreateProductAsync(stock: 3);
        var order = await Client.CreateOrderAsync(customer.Id, (notebook.Id, 2), (mouse.Id, 3));

        Api.Clock.Now = ConfirmedAt;

        var confirmed = (await Client.ConfirmAsync(order.Id)).ReadOk<OrderBody>();

        Assert.Equivalent(order with { Status = "confirmed", ConfirmedAt = ConfirmedAt }, confirmed, strict: true);
        Assert.Equivalent(confirmed, await Client.GetOrderAsync(order.Id), strict: true);
        Assert.Equal(
            new OrderRow("Confirmed", order.TotalAmount, ConfirmedAt, null),
            await Database.OrderAsync(order.Id));
        Assert.Equal(8, await Database.StockOfAsync(notebook.Id));
        Assert.Equal(0, await Database.StockOfAsync(mouse.Id));
        Assert.Equal(
            [new MovementRow(notebook.Id, "OrderOut", 2, null), new MovementRow(mouse.Id, "OrderOut", 3, null)],
            (await Database.MovementsOfOrderAsync(order.Id)).OrderBy(movement => movement.ProductId));
    }

    [Fact]
    public async Task Confirm_OneItemWithoutStock_ChangesNoProduct()
    {
        var customer = await Client.CreateCustomerAsync();
        var available = await Client.CreateProductAsync(stock: 10);
        var scarce = await Client.CreateProductAsync(stock: 1);
        var order = await Client.CreateOrderAsync(customer.Id, (available.Id, 2), (scarce.Id, 2));

        await AssertRejectedAsync(409, "insufficient_stock", () => Client.ConfirmAsync(order.Id));

        Assert.Equal("Pending", (await Database.OrderAsync(order.Id)).Status);
        Assert.Equal(10, await Database.StockOfAsync(available.Id));
        Assert.Equal(1, await Database.StockOfAsync(scarce.Id));
        Assert.Empty(await Database.MovementsOfOrderAsync(order.Id));
    }

    [Fact]
    public async Task Confirm_AlreadyConfirmedOrCanceled_IsConflictWithoutEffect()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(stock: 10);
        var confirmed = await Client.CreateConfirmedOrderAsync(customer.Id, (product.Id, 2));
        var canceled = await Client.CreateOrderAsync(customer.Id, (product.Id, 20));

        (await Client.CancelAsync(canceled.Id)).ReadOk<OrderBody>();
        await AssertRejectedAsync(409, "invalid_order_state", () => Client.ConfirmAsync(confirmed.Id));
        await Client.ChangeCustomerStatusAsync(customer.Id, false);
        await AssertRejectedAsync(409, "invalid_order_state", () => Client.ConfirmAsync(canceled.Id));
    }

    [Fact]
    public async Task Confirm_InactiveCustomerProductAndNoStock_ReportsEachReasonInOrder()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync();
        var order = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));

        await Client.ChangeCustomerStatusAsync(customer.Id, false);
        await Client.ChangeProductStatusAsync(product.Id, false);
        await AssertRejectedAsync(409, "customer_inactive", () => Client.ConfirmAsync(order.Id));
        await Client.ChangeCustomerStatusAsync(customer.Id, true);
        await AssertRejectedAsync(409, "product_inactive", () => Client.ConfirmAsync(order.Id));
        await Client.ChangeProductStatusAsync(product.Id, true);
        await AssertRejectedAsync(409, "insufficient_stock", () => Client.ConfirmAsync(order.Id));
        await Client.AddStockAsync(product.Id, 1);
        (await Client.ConfirmAsync(order.Id)).ReadOk<OrderBody>();

        Assert.Equal(0, await Database.StockOfAsync(product.Id));
    }
}
