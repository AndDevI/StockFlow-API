namespace StockFlow.IntegrationTests.Support;

[Collection(DatabaseCollection.Name)]
public abstract class IntegrationTest(DatabaseFixture fixture) : IAsyncLifetime
{
    internal ApiFactory Api => fixture.Api;

    internal DatabaseProbe Database => fixture.Database;

    internal StockFlowClient Client { get; } = new(fixture.Api.CreateClient());

    public async Task InitializeAsync()
    {
        Api.ResetDoubles();
        await Database.ResetAsync();
    }

    public Task DisposeAsync() => Database.AssertStockMatchesHistoryAsync();

    internal async Task<Problem> AssertRejectedAsync(int status, string code, Func<Task<ApiResponse>> send)
    {
        var before = await Database.CaptureAsync();
        var problem = (await send()).ReadProblem(status, code);

        Assert.Equal(before, await Database.CaptureAsync());

        return problem;
    }

    internal async Task AssertInvalidAsync(string field, Func<Task<ApiResponse>> send)
    {
        var problem = await AssertRejectedAsync(400, "validation_error", send);

        Assert.Equal(field, Assert.Single(problem.Errors.Keys));
    }

    internal async Task<(OrderBody Order, ProductBody First, ProductBody Second)> CreateOrderOfTwoProductsAsync()
    {
        var customer = await Client.CreateCustomerAsync();
        var first = await Client.CreateProductAsync(stock: 10);
        var second = await Client.CreateProductAsync(stock: 10);

        return (await Client.CreateOrderAsync(customer.Id, (first.Id, 2), (second.Id, 3)), first, second);
    }
}
