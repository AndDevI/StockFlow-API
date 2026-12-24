using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Resources;

public sealed class StockMovementsTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Create_ManualIn_IncreasesTheBalanceAtTheLocation()
    {
        var product = await Client.CreateProductAsync();

        Api.Clock.Now = ManualClock.Start.AddHours(1);

        var response = await Client.MoveStockAsync(product.Id, "manualIn", 10, " Estoque inicial ");
        var created = response.ReadCreated<MovementBody>();

        Assert.Equal(
            new MovementBody(
                Id: created.Id,
                ProductId: product.Id,
                OrderId: null,
                Type: "manualIn",
                Quantity: 10,
                Reason: "Estoque inicial",
                CreatedAt: ManualClock.Start.AddHours(1)),
            created);
        Assert.Equal($"/api/v1/stock/movements/{created.Id}", response.Location?.AbsolutePath);
        Assert.Equal(created, await Client.GetOkAsync<MovementBody>($"/stock/movements/{created.Id}"));
        Assert.Equal(product with { StockQuantity = 10 }, await Client.GetProductAsync(product.Id));
        Assert.Equal(
            [new MovementRow(product.Id, "ManualIn", 10, "Estoque inicial")],
            await Database.MovementsOfProductAsync(product.Id));
    }

    [Fact]
    public async Task Create_ManualOut_DecreasesUntilTheBalanceIsOver()
    {
        var product = await Client.CreateProductAsync(stock: 10);

        await AssertRejectedAsync(
            409,
            "insufficient_stock",
            () => Client.MoveStockAsync(product.Id, "manualOut", 11));
        (await Client.MoveStockAsync(product.Id, "manualOut", 4)).ReadCreated<MovementBody>();
        Assert.Equal(6, await Database.StockOfAsync(product.Id));
        (await Client.MoveStockAsync(product.Id, "manualOut", 6)).ReadCreated<MovementBody>();
        Assert.Equal(0, await Database.StockOfAsync(product.Id));
    }

    [Theory]
    [InlineData("""{"productId":PRODUCT,"type":"orderOut","quantity":1,"reason":"Ajuste"}""", "type")]
    [InlineData("""{"productId":PRODUCT,"type":"orderReversal","quantity":1,"reason":"Ajuste"}""", "type")]
    [InlineData("""{"productId":PRODUCT,"type":"abc","quantity":1,"reason":"Ajuste"}""", "type")]
    [InlineData("""{"productId":PRODUCT,"type":0,"quantity":1,"reason":"Ajuste"}""", "type")]
    [InlineData("""{"productId":PRODUCT,"type":"0","quantity":1,"reason":"Ajuste"}""", "type")]
    [InlineData("""{"productId":PRODUCT,"quantity":1,"reason":"Ajuste"}""", "type")]
    [InlineData("""{"productId":PRODUCT,"type":"manualIn","reason":"Ajuste"}""", "quantity")]
    [InlineData("""{"productId":PRODUCT,"type":"manualIn","quantity":0,"reason":"Ajuste"}""", "quantity")]
    [InlineData("""{"productId":PRODUCT,"type":"manualIn","quantity":-1,"reason":"Ajuste"}""", "quantity")]
    [InlineData("""{"productId":PRODUCT,"type":"manualIn","quantity":2147483648,"reason":"Ajuste"}""", "quantity")]
    [InlineData("""{"productId":PRODUCT,"type":"manualIn","quantity":1}""", "reason")]
    [InlineData("""{"productId":PRODUCT,"type":"manualIn","quantity":1,"reason":"  "}""", "reason")]
    [InlineData("""{"productId":0,"type":"manualIn","quantity":1,"reason":"Ajuste"}""", "productId")]
    [InlineData("""{"type":"manualIn","quantity":1,"reason":"Ajuste"}""", "productId")]
    [InlineData("""{"productId":PRODUCT,"type":"manualIn","quantity":1,"reason":"Ajuste","orderId":1}""", "orderId")]
    public async Task Create_InvalidBody_IsRejectedWithoutEffect(string template, string field)
    {
        var product = await Client.CreateProductAsync(stock: 5);
        var body = template.Replace("PRODUCT", $"{product.Id}", StringComparison.Ordinal);

        await AssertInvalidAsync(field, () => Client.PostAsync("/stock/movements", body));
    }

    [Fact]
    public async Task Create_ReasonAboveTheLimit_IsRejectedWithoutEffect()
    {
        var product = await Client.CreateProductAsync();

        await AssertInvalidAsync(
            "reason",
            () => Client.MoveStockAsync(product.Id, "manualIn", 1, new string('m', 501)));
    }

    [Fact]
    public async Task Create_InactiveProduct_AllowsOnlyTheEntry()
    {
        var product = await Client.CreateProductAsync(stock: 5, isActive: false);

        await AssertRejectedAsync(409, "product_inactive", () => Client.MoveStockAsync(product.Id, "manualOut", 1));
        (await Client.MoveStockAsync(product.Id, "manualIn", 2)).ReadCreated<MovementBody>();

        Assert.Equal(7, await Database.StockOfAsync(product.Id));
    }

    [Fact]
    public async Task Create_AboveTheIntegerLimit_IsConflictWithoutEffect()
    {
        var product = await Client.CreateProductAsync(stock: int.MaxValue);

        Assert.Equal(int.MaxValue, product.StockQuantity);
        await AssertRejectedAsync(409, "stock_limit_exceeded", () => Client.MoveStockAsync(product.Id, "manualIn", 1));
    }

    [Fact]
    public async Task AnyOperation_MissingProductOrMovement_IsNotFound()
    {
        const long missing = long.MaxValue;

        await AssertRejectedAsync(404, "product_not_found", () => Client.MoveStockAsync(missing, "manualIn", 1));

        foreach (var id in new[] { 0, -1, missing })
        {
            await AssertRejectedAsync(
                404,
                "stock_movement_not_found",
                () => Client.GetAsync($"/stock/movements/{id}"));
        }
    }

    [Fact]
    public async Task List_EveryTypeAndFilter_ReturnsOnlyTheMatches()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync();
        var other = await Client.CreateProductAsync();
        var manualIn = await Client.AddStockAsync(product.Id, 10);

        Api.Clock.Now = ManualClock.Start.AddDays(1);

        var manualOut = (await Client.MoveStockAsync(product.Id, "manualOut", 1)).ReadCreated<MovementBody>();
        var otherIn = await Client.AddStockAsync(other.Id, 1);

        Api.Clock.Now = ManualClock.Start.AddDays(2);

        var order = await Client.CreateConfirmedOrderAsync(customer.Id, (product.Id, 2));

        Api.Clock.Now = ManualClock.Start.AddDays(3);
        (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>();

        var orderOut = Assert.Single(await ListAsync("?type=orderOut"));
        var orderReversal = Assert.Single(await ListAsync("?type=orderReversal"));

        Assert.Equal(
            new MovementBody(orderOut.Id, product.Id, order.Id, "orderOut", 2, null, ManualClock.Start.AddDays(2)),
            orderOut);
        Assert.Equal(
            new MovementBody(
                orderReversal.Id,
                product.Id,
                order.Id,
                "orderReversal",
                2,
                null,
                ManualClock.Start.AddDays(3)),
            orderReversal);
        Assert.Equal(orderOut, await Client.GetOkAsync<MovementBody>($"/stock/movements/{orderOut.Id}"));
        Assert.Equal(orderReversal, await Client.GetOkAsync<MovementBody>($"/stock/movements/{orderReversal.Id}"));
        Assert.Equal([orderReversal, orderOut, otherIn, manualOut, manualIn], await ListAsync(""));
        Assert.Equal([orderReversal, orderOut, manualOut, manualIn], await ListAsync($"?productId={product.Id}"));
        Assert.Equal([otherIn, manualIn], await ListAsync("?type=manualIn"));
        Assert.Equal([manualOut], await ListAsync("?type=manualOut"));
        Assert.Equal([orderReversal, orderOut], await ListAsync("?from=2026-01-12T12:00:00Z"));
        Assert.Equal([otherIn, manualOut, manualIn], await ListAsync("?to=2026-01-12T12:00:00Z"));
        Assert.Equal(
            [manualOut],
            await ListAsync($"?productId={product.Id}&type=manualOut&from=2026-01-11&to=2026-01-12"));
        Assert.Empty(await ListAsync($"?productId={long.MaxValue}"));
        Assert.Equal(9, await Database.StockOfAsync(product.Id));
    }

    private async Task<IReadOnlyList<MovementBody>> ListAsync(string query)
    {
        var list = await Client.GetOkAsync<ListBody<MovementBody>>($"/stock/movements{query}");

        Assert.Equal(list.Items.Count, list.TotalItems);

        return list.Items;
    }
}
