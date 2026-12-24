using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Infrastructure.Persistence;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Transactions;

public sealed class DatabaseConstraintsTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task DirectSql_InvalidValues_AreRefused()
    {
        var (customer, product, order) = await CreateHistoryAsync();

        await AssertRefusedAsync(
            "CK_Products_StockQuantity",
            $"UPDATE Products SET StockQuantity = -1 WHERE Id = {product.Id}");
        await AssertRefusedAsync("CK_Products_UnitPrice", $"UPDATE Products SET UnitPrice = 0 WHERE Id = {product.Id}");
        await AssertRefusedAsync("CK_Orders_TotalAmount", $"UPDATE Orders SET TotalAmount = 0 WHERE Id = {order.Id}");
        await AssertRefusedAsync("CK_Orders_Status", $"UPDATE Orders SET Status = 'Shipped' WHERE Id = {order.Id}");
        await AssertRefusedAsync(
            "CK_OrderItems_Quantity",
            $"UPDATE OrderItems SET Quantity = 0 WHERE OrderId = {order.Id}");
        await AssertRefusedAsync(
            "CK_OrderItems_UnitPrice",
            $"UPDATE OrderItems SET UnitPrice = 0 WHERE OrderId = {order.Id}");
        await AssertRefusedAsync(
            "CK_StockMovements_Quantity",
            $"UPDATE StockMovements SET Quantity = 0 WHERE OrderId = {order.Id}");
        await AssertRefusedAsync(
            "CK_StockMovements_Type",
            $"UPDATE StockMovements SET Reason = NULL WHERE ProductId = {product.Id} AND OrderId IS NULL");
        await AssertRefusedAsync(
            "CK_StockMovements_Type",
            $"UPDATE StockMovements SET OrderId = NULL WHERE OrderId = {order.Id}");
        await AssertRefusedAsync(
            "FK_Orders_Customers_CustomerId",
            $"UPDATE Orders SET CustomerId = {customer.Id + 1} WHERE Id = {order.Id}");
    }

    [Fact]
    public async Task DirectSql_RepeatedKeys_AreRefused()
    {
        var (customer, product, order) = await CreateHistoryAsync();

        await AssertRefusedAsync(
            "UX_OrderItems_OrderId_ProductId",
            $"""
            INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice)
            VALUES ({order.Id}, {product.Id}, 1, 1)
            """);
        await AssertRefusedAsync(
            "UX_StockMovements_OrderId_ProductId_Type",
            $"""
            INSERT INTO StockMovements (ProductId, OrderId, Type, Quantity, CreatedAt)
            VALUES ({product.Id}, {order.Id}, 'OrderOut', 1, SYSUTCDATETIME())
            """);
        await AssertRefusedAsync(
            "UX_Products_Sku",
            $"""
            INSERT INTO Products (Sku, Name, UnitPrice, StockQuantity, IsActive, CreatedAt)
            VALUES ({product.Sku}, 'Outro', 1, 0, 1, SYSUTCDATETIME())
            """);
        await AssertRefusedAsync(
            "UX_Customers_Email",
            $"""
            INSERT INTO Customers (Name, Email, IsActive, CreatedAt)
            VALUES ('Outro', {customer.Email}, 1, SYSUTCDATETIME())
            """);
    }

    [Fact]
    public async Task DirectSql_DeletingRecordsWithHistory_IsRefused()
    {
        var (customer, product, order) = await CreateHistoryAsync();

        await AssertRefusedAsync("FK_", $"DELETE FROM Products WHERE Id = {product.Id}");
        await AssertRefusedAsync("FK_Orders_Customers_CustomerId", $"DELETE FROM Customers WHERE Id = {customer.Id}");
        await AssertRefusedAsync("FK_", $"DELETE FROM Orders WHERE Id = {order.Id}");
    }

    [Fact]
    public async Task Migrations_AppliedToAnEmptyDatabase_MatchTheModel()
    {
        await using var scope = Api.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<StockFlowDbContext>().Database;

        Assert.Empty(await database.GetPendingMigrationsAsync());
        Assert.False(database.HasPendingModelChanges());
    }

    private async Task<(CustomerBody Customer, ProductBody Product, OrderBody Order)> CreateHistoryAsync()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(stock: 10);

        return (customer, product, await Client.CreateConfirmedOrderAsync(customer.Id, (product.Id, 2)));
    }

    private async Task AssertRefusedAsync(string constraint, FormattableString sql)
    {
        var before = await Database.CaptureAsync();
        var exception = await Assert.ThrowsAsync<SqlException>(() => Database.ExecuteAsync(sql));

        Assert.Contains(constraint, exception.Message, StringComparison.Ordinal);
        Assert.Equal(before, await Database.CaptureAsync());
    }
}
