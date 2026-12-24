using System.Net;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Transactions;

public sealed class ConcurrencyTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private const string Conflict = "concurrency_conflict";
    private const int Crowd = 10;

    [Fact]
    public async Task Confirm_TwoOrdersForTheLastUnit_OnlyOneIsConfirmed()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(stock: 1);
        var first = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));
        var second = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));
        var responses = await RaceAsync(() => Client.ConfirmAsync(first.Id), () => Client.ConfirmAsync(second.Id));
        var winner = AssertSingleWinner(responses, HttpStatusCode.OK, Conflict).ReadOk<OrderBody>();
        var loserId = winner.Id == first.Id ? second.Id : first.Id;

        Assert.Equal(0, await Database.StockOfAsync(product.Id));
        Assert.Equal("Confirmed", (await Database.OrderAsync(winner.Id)).Status);
        Assert.Equal(new OrderRow("Pending", 10.00m, null, null), await Database.OrderAsync(loserId));
        Assert.Equal(
            [new MovementRow(product.Id, "OrderOut", 1, null)],
            await Database.MovementsOfOrderAsync(winner.Id));
        Assert.Empty(await Database.MovementsOfOrderAsync(loserId));
        await AssertRejectedAsync(409, "insufficient_stock", () => Client.ConfirmAsync(loserId));
    }

    [Fact]
    public async Task Confirm_SameOrderManyTimes_DecreasesTheStockOnce()
    {
        var (order, first, second) = await CreateOrderOfTwoProductsAsync();
        var responses = await RaceAsync(Repeat(() => Client.ConfirmAsync(order.Id)));

        AssertSingleWinner(responses, HttpStatusCode.OK, Conflict);
        Assert.Equal("Confirmed", (await Database.OrderAsync(order.Id)).Status);
        Assert.Equal(8, await Database.StockOfAsync(first.Id));
        Assert.Equal(7, await Database.StockOfAsync(second.Id));
        Assert.Equal(["OrderOut", "OrderOut"], await MovementTypesAsync(order.Id));
    }

    [Fact]
    public async Task Cancel_SameConfirmedOrderManyTimes_RestoresTheStockOnce()
    {
        var (order, first, second) = await CreateOrderOfTwoProductsAsync();

        (await Client.ConfirmAsync(order.Id)).ReadOk<OrderBody>();

        var responses = await RaceAsync(Repeat(() => Client.CancelAsync(order.Id)));

        AssertSingleWinner(responses, HttpStatusCode.OK, Conflict);
        Assert.Equal("Canceled", (await Database.OrderAsync(order.Id)).Status);
        Assert.Equal(10, await Database.StockOfAsync(first.Id));
        Assert.Equal(10, await Database.StockOfAsync(second.Id));
        Assert.Equal(
            ["OrderOut", "OrderOut", "OrderReversal", "OrderReversal"],
            await MovementTypesAsync(order.Id));
    }

    [Fact]
    public async Task Cancel_SamePendingOrderManyTimes_IsSavedOnce()
    {
        var (order, _, _) = await CreateOrderOfTwoProductsAsync();
        var responses = await RaceAsync(Repeat(() => Client.CancelAsync(order.Id)));

        AssertSingleWinner(responses, HttpStatusCode.OK, Conflict);
        Assert.Equal("Canceled", (await Database.OrderAsync(order.Id)).Status);
        Assert.Empty(await MovementTypesAsync(order.Id));
    }

    [Fact]
    public async Task ConfirmAndCancel_SamePendingOrder_OnlyOneIsSaved()
    {
        var (order, first, _) = await CreateOrderOfTwoProductsAsync();
        var responses = await RaceAsync(() => Client.ConfirmAsync(order.Id), () => Client.CancelAsync(order.Id));
        var winner = AssertSingleWinner(responses, HttpStatusCode.OK, Conflict).ReadOk<OrderBody>();
        var wasConfirmed = winner.Status == "confirmed";

        Assert.Equal(wasConfirmed ? "Confirmed" : "Canceled", (await Database.OrderAsync(order.Id)).Status);
        Assert.Equal(wasConfirmed ? 8 : 10, await Database.StockOfAsync(first.Id));
        Assert.Equal(wasConfirmed ? ["OrderOut", "OrderOut"] : [], await MovementTypesAsync(order.Id));
    }

    [Fact]
    public async Task Confirm_OrderCanceledBeforeTheSave_IsConflictWithoutEffect()
    {
        var (order, first, second) = await CreateOrderOfTwoProductsAsync();
        var late = await SaveAfterAsync(
            () => Client.ConfirmAsync(order.Id),
            async () => (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>());

        late.ReadProblem(409, Conflict);
        Assert.Equal("Canceled", (await Database.OrderAsync(order.Id)).Status);
        Assert.Equal(10, await Database.StockOfAsync(first.Id));
        Assert.Equal(10, await Database.StockOfAsync(second.Id));
        Assert.Empty(await MovementTypesAsync(order.Id));
    }

    [Fact]
    public async Task Cancel_OrderConfirmedBeforeTheSave_IsConflictAndCanBeRepeated()
    {
        var (order, first, _) = await CreateOrderOfTwoProductsAsync();
        var late = await SaveAfterAsync(
            () => Client.CancelAsync(order.Id),
            async () => (await Client.ConfirmAsync(order.Id)).ReadOk<OrderBody>());

        late.ReadProblem(409, Conflict);
        Assert.Equal("Confirmed", (await Database.OrderAsync(order.Id)).Status);
        Assert.Equal(8, await Database.StockOfAsync(first.Id));
        Assert.Equal(["OrderOut", "OrderOut"], await MovementTypesAsync(order.Id));

        (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>();

        Assert.Equal(10, await Database.StockOfAsync(first.Id));
    }

    [Fact]
    public async Task Confirm_ProductChangedBeforeTheSave_IsConflictWithoutRetry()
    {
        var (order, first, second) = await CreateOrderOfTwoProductsAsync();
        var savesBefore = Api.Saves.Count;
        var late = await SaveAfterAsync(
            () => Client.ConfirmAsync(order.Id),
            () => Client.ChangePriceAsync(second, 99.99m));

        late.ReadProblem(409, Conflict);
        Assert.Equal(2, Api.Saves.Count - savesBefore);
        Assert.Equal("Pending", (await Database.OrderAsync(order.Id)).Status);
        Assert.Equal(10, await Database.StockOfAsync(first.Id));
        Assert.Equal(10, await Database.StockOfAsync(second.Id));
        Assert.Empty(await MovementTypesAsync(order.Id));
    }

    [Fact]
    public async Task ManualOut_TwiceForTheLastUnit_OnlyOneIsRecorded()
    {
        var product = await Client.CreateProductAsync(stock: 1);
        var responses = await RaceAsync(
            () => Client.MoveStockAsync(product.Id, "manualOut", 1),
            () => Client.MoveStockAsync(product.Id, "manualOut", 1));

        AssertSingleWinner(responses, HttpStatusCode.Created, Conflict);
        Assert.Equal(0, await Database.StockOfAsync(product.Id));
        Assert.Equal(
            [
                new MovementRow(product.Id, "ManualIn", 1, "Estoque inicial"),
                new MovementRow(product.Id, "ManualOut", 1, "Ajuste")
            ],
            await Database.MovementsOfProductAsync(product.Id));
    }

    [Fact]
    public async Task ManualOutAndConfirm_LastUnit_OnlyOneTakesIt()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(stock: 1);
        var order = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));
        var responses = await RaceAsync(
            () => Client.ConfirmAsync(order.Id),
            () => Client.MoveStockAsync(product.Id, "manualOut", 1));

        Assert.Single(responses, response => response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict)
            .ReadProblem(409, Conflict);
        Assert.Equal(0, await Database.StockOfAsync(product.Id));
        Assert.Equal(2, (await Database.MovementsOfProductAsync(product.Id)).Count);
    }

    [Fact]
    public async Task Confirm_SameProductsInOppositeOrder_NeverFailsUnexpectedly()
    {
        var customer = await Client.CreateCustomerAsync();
        var first = await Client.CreateProductAsync(stock: 100);
        var second = await Client.CreateProductAsync(stock: 100);

        for (var round = 1; round <= 10; round++)
        {
            var ascending = await Client.CreateOrderAsync(customer.Id, (first.Id, 1), (second.Id, 2));
            var descending = await Client.CreateOrderAsync(customer.Id, (second.Id, 2), (first.Id, 1));
            var responses = await RaceAsync(
                () => Client.ConfirmAsync(ascending.Id),
                () => Client.ConfirmAsync(descending.Id));
            var winner = AssertSingleWinner(responses, HttpStatusCode.OK, Conflict).ReadOk<OrderBody>();
            var loserId = winner.Id == ascending.Id ? descending.Id : ascending.Id;

            (await Client.ConfirmAsync(loserId)).ReadOk<OrderBody>();

            Assert.Equal(100 - (2 * round), await Database.StockOfAsync(first.Id));
            Assert.Equal(100 - (4 * round), await Database.StockOfAsync(second.Id));
        }
    }

    [Fact]
    public async Task MixedOperations_WithoutCoordination_KeepTheHistoryConsistent()
    {
        var customer = await Client.CreateCustomerAsync();
        var first = await Client.CreateProductAsync(stock: 20);
        var second = await Client.CreateProductAsync(stock: 20);
        var requests = new List<Func<Task<ApiResponse>>>();

        for (var index = 0; index < Crowd; index++)
        {
            var order = await Client.CreateOrderAsync(customer.Id, (first.Id, 3), (second.Id, 1));

            requests.Add(() => Client.ConfirmAsync(order.Id));
            requests.Add(() => Client.CancelAsync(order.Id));
            requests.Add(() => Client.MoveStockAsync(first.Id, "manualOut", 2));
            requests.Add(() => Client.MoveStockAsync(second.Id, "manualIn", 1));
        }

        var responses = await RunTogetherAsync(requests);

        Assert.All(
            responses.Where(response => response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Created)),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        Assert.Contains(responses, response => response.StatusCode != HttpStatusCode.Conflict);
        await Database.AssertStockMatchesHistoryAsync();
    }

    [Fact]
    public async Task Confirm_ChosenAsDeadlockVictim_IsConflictWithoutEffect()
    {
        var (order, first, second) = await CreateOrderOfTwoProductsAsync();
        var before = await Database.CaptureAsync();

        await using var rival = await Database.OpenSessionAsync();

        await rival.ExecuteAsync($"SET DEADLOCK_PRIORITY HIGH; BEGIN TRANSACTION;");
        await rival.ExecuteAsync($"UPDATE Products SET Name = Name WHERE Id = {second.Id}");

        var confirmation = Client.ConfirmAsync(order.Id);

        await Database.WaitUntilBlockedByAsync(rival);
        await rival.ExecuteAsync($"UPDATE Products SET Name = Name WHERE Id = {first.Id}");
        await rival.ExecuteAsync($"ROLLBACK TRANSACTION");

        (await confirmation).ReadProblem(409, Conflict);
        Assert.Equal(before, await Database.CaptureAsync());
        (await Client.ConfirmAsync(order.Id)).ReadOk<OrderBody>();
    }

    [Fact]
    public async Task Create_SameSkuManyTimes_CreatesOneProduct()
    {
        var body = new { sku = "NOTE-001", name = "Notebook", unitPrice = 1m };
        var responses = await RaceAsync(Repeat(() => Client.PostAsync("/products", body)));

        AssertSingleWinner(responses, HttpStatusCode.Created, "duplicate_sku");
        Assert.Equal(1, await Database.ScalarAsync<int>($"SELECT COUNT(*) FROM Products"));
    }

    [Fact]
    public async Task Create_SameEmailManyTimes_CreatesOneCustomerWithoutLoggingTheEmail()
    {
        const string email = "marcador-duplicado@example.com";
        var responses = await RaceAsync(Repeat(() => Client.PostAsync("/customers", new { name = "Ana", email })));

        AssertSingleWinner(responses, HttpStatusCode.Created, "duplicate_email");
        Assert.Equal(1, await Database.ScalarAsync<int>($"SELECT COUNT(*) FROM Customers"));
        Assert.Equal(Crowd - 1, Api.Logs.Records.Count(record => record.EventId.Name == "BusinessRuleRejected"));
        Assert.DoesNotContain(email, Api.Logs.TextWithoutRequestPath, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UpdateAndChangeStatus_SameProduct_OnlyOneIsSaved()
    {
        var product = await Client.CreateProductAsync();
        var body = new { sku = product.Sku, name = "Novo", unitPrice = 1m };
        var responses = await RaceAsync(
            () => Client.PutAsync($"/products/{product.Id}", body),
            () => Client.PatchAsync($"/products/{product.Id}/status", new { isActive = false }));
        var winner = AssertSingleWinner(responses, HttpStatusCode.OK, Conflict).ReadOk<ProductBody>();

        Assert.Equal(winner, await Client.GetProductAsync(product.Id));
        Assert.True(winner.Name == "Novo" ^ !winner.IsActive);
    }

    private static Func<Task<ApiResponse>>[] Repeat(Func<Task<ApiResponse>> request) =>
        Enumerable.Repeat(request, Crowd).ToArray();

    private static ApiResponse AssertSingleWinner(ApiResponse[] responses, HttpStatusCode success, string loserCode)
    {
        Assert.All(
            responses.Where(response => response.StatusCode != success),
            loser => loser.ReadProblem(409, loserCode));

        return Assert.Single(responses, response => response.StatusCode == success);
    }

    private static Task<ApiResponse[]> RunTogetherAsync(IEnumerable<Func<Task<ApiResponse>>> requests) =>
        Task.WhenAll(requests.Select(request => Task.Run(request)));

    private async Task<ApiResponse[]> RaceAsync(params Func<Task<ApiResponse>>[] requests)
    {
        var rendezvous = new Rendezvous(requests.Length);

        Api.Saves.BeforeSave = rendezvous.ArriveAsync;

        var responses = await RunTogetherAsync(requests);

        Api.Saves.BeforeSave = null;
        rendezvous.AssertEveryoneArrived();

        return responses;
    }

    private async Task<ApiResponse> SaveAfterAsync(Func<Task<ApiResponse>> held, Func<Task> meanwhile)
    {
        var hold = new FirstSaveHold();

        Api.Saves.BeforeSave = hold.HoldAsync;

        var response = held();

        await hold.WaitForArrivalAsync();
        await meanwhile();
        hold.Release();

        return await response;
    }

    private async Task<IEnumerable<string>> MovementTypesAsync(long orderId) =>
        (await Database.MovementsOfOrderAsync(orderId))
            .Select(movement => movement.Type)
            .Order(StringComparer.Ordinal);
}
