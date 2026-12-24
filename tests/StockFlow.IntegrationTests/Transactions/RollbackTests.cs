using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Transactions;

public sealed class RollbackTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private const int CheckViolation = 547;

    [Fact]
    public async Task Confirm_FailureWhileSaving_UndoesEverythingAndCanBeRepeated()
    {
        var (order, _, second) = await CreateOrderOfTwoProductsAsync();

        await Database.FailMovementsAsync("OrderOut", second.Id);
        await AssertUndoneAsync(() => Client.ConfirmAsync(order.Id));
        await Database.AllowMovementsAsync();

        Assert.Equal("confirmed", (await Client.ConfirmAsync(order.Id)).ReadOk<OrderBody>().Status);
        Assert.Equal(7, await Database.StockOfAsync(second.Id));
    }

    [Fact]
    public async Task Cancel_FailureWhileSaving_UndoesEverythingAndCanBeRepeated()
    {
        var (order, _, second) = await CreateOrderOfTwoProductsAsync();

        (await Client.ConfirmAsync(order.Id)).ReadOk<OrderBody>();
        await Database.FailMovementsAsync("OrderReversal", second.Id);
        await AssertUndoneAsync(() => Client.CancelAsync(order.Id));
        await Database.AllowMovementsAsync();

        Assert.Equal("canceled", (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>().Status);
        Assert.Equal(10, await Database.StockOfAsync(second.Id));
    }

    [Theory]
    [InlineData("manualIn", "ManualIn")]
    [InlineData("manualOut", "ManualOut")]
    public async Task ManualMovement_FailureWhileSaving_KeepsTheBalance(string type, string storedType)
    {
        var product = await Client.CreateProductAsync(stock: 10);

        await Database.FailMovementsAsync(storedType, product.Id);
        await AssertUndoneAsync(() => Client.MoveStockAsync(product.Id, type, 1));

        Assert.Equal(10, await Database.StockOfAsync(product.Id));
    }

    [Fact]
    public async Task Confirm_MovementAlreadyRecorded_IsRefusedByTheUniqueIndex()
    {
        var (order, _, second) = await CreateOrderOfTwoProductsAsync();

        await Database.ExecuteAsync(
            $"""
            INSERT INTO StockMovements (ProductId, OrderId, Type, Quantity, CreatedAt)
            VALUES ({second.Id}, {order.Id}, 'OrderOut', 3, SYSUTCDATETIME())
            """);
        await AssertRejectedAsync(409, "concurrency_conflict", () => Client.ConfirmAsync(order.Id));
        await Database.ExecuteAsync($"DELETE FROM StockMovements WHERE OrderId = {order.Id}");
    }

    private async Task AssertUndoneAsync(Func<Task<ApiResponse>> send)
    {
        Api.Logs.Clear();

        var problem = await AssertRejectedAsync(500, "internal_error", send);
        var failure = Api.Logs.SingleEvent("UnhandledException");

        Assert.Equal("Ocorreu uma falha inesperada. Use o traceId para localizar o registro no log.", problem.Detail);
        Assert.Equal(CheckViolation, Assert.IsType<SqlException>(failure.Exception?.GetBaseException()).Number);
        Assert.Equal(problem.TraceId, failure.FieldValue("TraceId"));
        Assert.Equal(problem.TraceId, failure.ScopeValue("TraceId"));
        Assert.Same(failure, Assert.Single(Api.Logs.Records, record => record.Level >= LogLevel.Error));
    }
}
