using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Resources;

public sealed class ProjectionTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private static readonly DateTime Second = ManualClock.Start.AddHours(1);
    private static readonly DateTime Third = ManualClock.Start.AddHours(2);

    [Fact]
    public async Task Product_EveryFieldDistinct_IsTheSameInPostDetailAndList()
    {
        var body = new { sku = "SKU-DISTINTO", name = "Nome", description = "Descrição", unitPrice = 12.34m };
        var created = (await Client.PostAsync("/products", body)).ReadCreated<ProductBody>();

        await AssertReadAsync($"/products/{created.Id}", "/products", created);
        await Client.AddStockAsync(created.Id, 56);

        Api.Clock.Now = Second;
        await Client.ChangeProductStatusAsync(created.Id, false);

        await AssertReadAsync(
            $"/products/{created.Id}",
            "/products",
            new ProductBody(
                Id: created.Id,
                Sku: "SKU-DISTINTO",
                Name: "Nome",
                Description: "Descrição",
                UnitPrice: 12.34m,
                StockQuantity: 56,
                IsActive: false,
                CreatedAt: ManualClock.Start,
                UpdatedAt: Second));
    }

    [Fact]
    public async Task Customer_EveryFieldDistinct_IsTheSameInPostDetailAndList()
    {
        var body = new
        {
            name = "Nome",
            email = "distinto@example.com",
            zipCode = "01001000",
            street = "Rua",
            number = "123",
            city = "Cidade",
            state = "SP"
        };
        var created = (await Client.PostAsync("/customers", body)).ReadCreated<CustomerBody>();

        await AssertReadAsync($"/customers/{created.Id}", "/customers", created);

        Api.Clock.Now = Second;
        await Client.ChangeCustomerStatusAsync(created.Id, false);

        await AssertReadAsync(
            $"/customers/{created.Id}",
            "/customers",
            new CustomerBody(
                Id: created.Id,
                Name: "Nome",
                Email: "distinto@example.com",
                IsActive: false,
                ZipCode: "01001000",
                Street: "Rua",
                Number: "123",
                City: "Cidade",
                State: "SP",
                CreatedAt: ManualClock.Start,
                UpdatedAt: Second));
    }

    [Fact]
    public async Task Order_EveryFieldDistinct_IsTheSameInPostDetailAndLists()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(unitPrice: 12.34m, stock: 10);
        var other = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));
        var created = await Client.CreateOrderAsync(customer.Id, (product.Id, 5));

        Assert.Equivalent(created, await Client.GetOrderAsync(created.Id), strict: true);

        Api.Clock.Now = Second;
        (await Client.ConfirmAsync(created.Id)).ReadOk<OrderBody>();
        Api.Clock.Now = Third;
        (await Client.CancelAsync(created.Id)).ReadOk<OrderBody>();

        var expected = new OrderSummaryBody(
            Id: created.Id,
            CustomerId: customer.Id,
            Status: "canceled",
            TotalAmount: 61.70m,
            CreatedAt: ManualClock.Start,
            ConfirmedAt: Second,
            CanceledAt: Third);
        var untouched = new OrderSummaryBody(other.Id, customer.Id, "pending", 12.34m, ManualClock.Start, null, null);
        var detail = await Client.GetOrderAsync(created.Id);

        Assert.Equal(
            expected,
            new OrderSummaryBody(
                detail.Id,
                detail.CustomerId,
                detail.Status,
                detail.TotalAmount,
                detail.CreatedAt,
                detail.ConfirmedAt,
                detail.CanceledAt));
        Assert.Equal(new OrderItemBody(product.Id, 5, 12.34m), Assert.Single(detail.Items));

        foreach (var path in new[] { "/orders", $"/customers/{customer.Id}/orders" })
        {
            Assert.Equal([expected, untouched], (await Client.GetOkAsync<ListBody<OrderSummaryBody>>(path)).Items);
        }
    }

    [Fact]
    public async Task StockMovement_EveryFieldDistinct_IsTheSameInPostDetailAndList()
    {
        var product = await Client.CreateProductAsync();

        Api.Clock.Now = Second;

        var created = (await Client.MoveStockAsync(product.Id, "manualIn", 78, "Motivo")).ReadCreated<MovementBody>();

        Assert.Equal(new MovementBody(created.Id, product.Id, null, "manualIn", 78, "Motivo", Second), created);
        await AssertReadAsync($"/stock/movements/{created.Id}", "/stock/movements", created);
    }

    private async Task AssertReadAsync<T>(string detailPath, string listPath, T expected)
        where T : notnull
    {
        Assert.Equal(expected, await Client.GetOkAsync<T>(detailPath));
        Assert.Equal(expected, Assert.Single((await Client.GetOkAsync<ListBody<T>>(listPath)).Items));
    }
}
