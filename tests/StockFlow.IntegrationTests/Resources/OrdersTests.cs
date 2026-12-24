using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Resources;

public sealed class OrdersTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Create_SeveralItems_IsPendingWithDatabasePricesAtTheLocation()
    {
        var customer = await Client.CreateCustomerAsync();
        var notebook = await Client.CreateProductAsync(unitPrice: 2500.00m);
        var mouse = await Client.CreateProductAsync(unitPrice: 10.10m, stock: 1);
        var response = await Client.PostOrderAsync(customer.Id, (notebook.Id, 2), (mouse.Id, 3));
        var created = response.ReadCreated<OrderBody>();

        Assert.Equivalent(
            new OrderBody(
                Id: created.Id,
                CustomerId: customer.Id,
                Status: "pending",
                TotalAmount: 5030.30m,
                CreatedAt: ManualClock.Start,
                ConfirmedAt: null,
                CanceledAt: null,
                Items: [new OrderItemBody(notebook.Id, 2, 2500.00m), new OrderItemBody(mouse.Id, 3, 10.10m)]),
            created,
            strict: true);
        Assert.Equal($"/api/v1/orders/{created.Id}", response.Location?.AbsolutePath);
        Assert.Equivalent(created, await Client.GetOrderAsync(created.Id), strict: true);
        Assert.Equal(0, await Database.StockOfAsync(notebook.Id));
        Assert.Equal(1, await Database.StockOfAsync(mouse.Id));
        Assert.Empty(await Database.MovementsOfOrderAsync(created.Id));
    }

    [Theory]
    [InlineData("""{"customerId":CUSTOMER}""", "items")]
    [InlineData("""{"customerId":CUSTOMER,"items":null}""", "items")]
    [InlineData("""{"customerId":CUSTOMER,"items":[]}""", "items")]
    [InlineData("""{"customerId":CUSTOMER,"items":[null]}""", "items")]
    [InlineData("""{"customerId":CUSTOMER,"items":[{"productId":PRODUCT}]}""", "items[0].quantity")]
    [InlineData("""{"customerId":CUSTOMER,"items":[{"productId":PRODUCT,"quantity":0}]}""", "items")]
    [InlineData("""{"customerId":CUSTOMER,"items":[{"productId":PRODUCT,"quantity":-1}]}""", "items")]
    [InlineData("""{"customerId":CUSTOMER,"items":[{"productId":PRODUCT,"quantity":1.5}]}""", "items[0].quantity")]
    [InlineData("""{"customerId":CUSTOMER,"items":[{"productId":PRODUCT,"quantity":2147483648}]}""", "items[0].quantity")]
    [InlineData("""{"customerId":CUSTOMER,"items":[{"productId":PRODUCT,"quantity":"2"}]}""", "items[0].quantity")]
    [InlineData("""{"customerId":CUSTOMER,"items":[{"productId":0,"quantity":1}]}""", "items[0].productId")]
    [InlineData("""{"customerId":CUSTOMER,"items":[{"quantity":1}]}""", "items[0].productId")]
    [InlineData("""{"customerId":0,"items":[{"productId":PRODUCT,"quantity":1}]}""", "customerId")]
    [InlineData("""{"items":[{"productId":PRODUCT,"quantity":1}]}""", "customerId")]
    [InlineData(
        """{"customerId":CUSTOMER,"items":[{"productId":PRODUCT,"quantity":1},{"productId":PRODUCT,"quantity":2}]}""",
        "items")]
    [InlineData(
        """{"customerId":CUSTOMER,"items":[{"productId":PRODUCT,"quantity":1,"unitPrice":0.01}]}""",
        "items[0].unitPrice")]
    [InlineData(
        """{"customerId":CUSTOMER,"totalAmount":1,"items":[{"productId":PRODUCT,"quantity":1}]}""",
        "totalAmount")]
    [InlineData(
        """{"customerId":CUSTOMER,"status":"confirmed","items":[{"productId":PRODUCT,"quantity":1}]}""",
        "status")]
    public async Task Create_InvalidBody_IsRejectedWithoutEffect(string template, string field)
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync();
        var body = template
            .Replace("CUSTOMER", $"{customer.Id}", StringComparison.Ordinal)
            .Replace("PRODUCT", $"{product.Id}", StringComparison.Ordinal);

        await AssertInvalidAsync(field, () => Client.PostAsync("/orders", body));
    }

    [Fact]
    public async Task Create_InvalidQuantityInOneItem_NamesTheProduct()
    {
        var customer = await Client.CreateCustomerAsync();
        var valid = await Client.CreateProductAsync();
        var invalid = await Client.CreateProductAsync();
        var problem = await AssertRejectedAsync(
            400,
            "validation_error",
            () => Client.PostOrderAsync(customer.Id, (valid.Id, 1), (invalid.Id, 0)));

        Assert.Contains($"{invalid.Id}", Assert.Single(problem.Errors["items"]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_MissingCustomerOrProduct_IsNotFoundWithoutEffect()
    {
        const long missing = long.MaxValue;
        var active = await Client.CreateCustomerAsync();
        var inactive = await Client.CreateCustomerAsync(isActive: false);
        var product = await Client.CreateProductAsync();

        await AssertRejectedAsync(404, "customer_not_found", () => Client.PostOrderAsync(missing, (missing, 1)));
        await AssertRejectedAsync(
            404,
            "product_not_found",
            () => Client.PostOrderAsync(active.Id, (product.Id, 1), (missing, 1)));
        await AssertRejectedAsync(404, "product_not_found", () => Client.PostOrderAsync(inactive.Id, (missing, 1)));
    }

    [Fact]
    public async Task Create_InactiveCustomerOrProduct_IsConflictWithoutEffect()
    {
        var active = await Client.CreateCustomerAsync();
        var inactive = await Client.CreateCustomerAsync(isActive: false);
        var product = await Client.CreateProductAsync(stock: 5);
        var inactiveProduct = await Client.CreateProductAsync(stock: 5, isActive: false);

        await AssertRejectedAsync(409, "customer_inactive", () => Client.PostOrderAsync(inactive.Id, (product.Id, 1)));
        await AssertRejectedAsync(
            409,
            "product_inactive",
            () => Client.PostOrderAsync(active.Id, (product.Id, 1), (inactiveProduct.Id, 1)));
    }

    [Fact]
    public async Task Create_TotalAboveTheLimit_IsRejectedWithoutEffect()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(unitPrice: 9999999999999999.99m);
        var problem = await AssertRejectedAsync(
            400,
            "order_total_overflow",
            () => Client.PostOrderAsync(customer.Id, (product.Id, 2)));

        Assert.Equal("items", Assert.Single(problem.Errors.Keys));
    }

    [Fact]
    public async Task ChangePrice_AfterTheOrder_KeepsTheHistoricalAmounts()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(unitPrice: 2500.00m, stock: 10);
        var order = await Client.CreateOrderAsync(customer.Id, (product.Id, 2));

        await Client.ChangePriceAsync(product, 9.99m);

        var consulted = await Client.GetOrderAsync(order.Id);
        var confirmed = (await Client.ConfirmAsync(order.Id)).ReadOk<OrderBody>();
        var canceled = (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>();
        var laterOrder = await Client.CreateOrderAsync(customer.Id, (product.Id, 2));

        Assert.All(
            [consulted, confirmed, canceled, await Client.GetOrderAsync(order.Id)],
            current =>
            {
                Assert.Equal(5000.00m, current.TotalAmount);
                Assert.Equal(new OrderItemBody(product.Id, 2, 2500.00m), Assert.Single(current.Items));
            });
        Assert.Equal(19.98m, laterOrder.TotalAmount);
    }

    [Fact]
    public async Task AnyOperation_MissingOrder_IsNotFound()
    {
        foreach (var id in new[] { 0, -1, long.MaxValue })
        {
            await AssertRejectedAsync(404, "order_not_found", () => Client.GetAsync($"/orders/{id}"));
            await AssertRejectedAsync(404, "order_not_found", () => Client.ConfirmAsync(id));
            await AssertRejectedAsync(404, "order_not_found", () => Client.CancelAsync(id));
        }
    }

    [Fact]
    public async Task List_AnyFilter_ReturnsOnlyTheMatchesWithoutItems()
    {
        var product = await Client.CreateProductAsync(stock: 10);
        var ana = await Client.CreateCustomerAsync();
        var bia = await Client.CreateCustomerAsync();
        var pending = await Client.CreateOrderAsync(ana.Id, (product.Id, 1));

        Api.Clock.Now = ManualClock.Start.AddDays(1);

        var confirmed = await Client.CreateConfirmedOrderAsync(ana.Id, (product.Id, 2));

        Api.Clock.Now = ManualClock.Start.AddDays(2);

        var canceled = await Client.CreateOrderAsync(bia.Id, (product.Id, 3));

        (await Client.CancelAsync(canceled.Id)).ReadOk<OrderBody>();

        await AssertListedAsync("", canceled.Id, confirmed.Id, pending.Id);
        await AssertListedAsync($"?customerId={ana.Id}", confirmed.Id, pending.Id);
        await AssertListedAsync("?status=pending", pending.Id);
        await AssertListedAsync("?status=confirmed", confirmed.Id);
        await AssertListedAsync("?status=canceled", canceled.Id);
        await AssertListedAsync("?from=2026-01-11T12:00:00Z", canceled.Id, confirmed.Id);
        await AssertListedAsync("?to=2026-01-11T12:00:00Z", pending.Id);
        await AssertListedAsync("?from=2026-01-11&to=2026-01-12", confirmed.Id);
        await AssertListedAsync(
            $"?customerId={ana.Id}&status=confirmed&from=2026-01-11T12:00:00Z&to=2026-01-12T12:00:00Z",
            confirmed.Id);
        await AssertListedAsync($"?customerId={bia.Id}&status=confirmed");
        await AssertListedAsync($"?customerId={long.MaxValue}");
    }

    private async Task AssertListedAsync(string query, params long[] expectedIds)
    {
        var list = await Client.GetOkAsync<ListBody<OrderSummaryBody>>($"/orders{query}");

        Assert.Equal(expectedIds, list.Items.Select(order => order.Id));
        Assert.Equal(expectedIds.Length, list.TotalItems);
    }
}
