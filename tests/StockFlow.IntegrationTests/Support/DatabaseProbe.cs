using Microsoft.Data.SqlClient;

namespace StockFlow.IntegrationTests.Support;

internal sealed class DatabaseProbe(string connectionString)
{
    private static readonly TimeSpan BlockingDeadline = TimeSpan.FromSeconds(10);

    public Task ResetAsync() =>
        ExecuteAsync(
            $"""
            ALTER TABLE StockMovements DROP CONSTRAINT IF EXISTS CK_StockMovements_ForcedFailure;
            DELETE FROM StockMovements;
            DELETE FROM OrderItems;
            DELETE FROM Orders;
            DELETE FROM Customers;
            DELETE FROM Products;
            """);

    public Task<string> CaptureAsync() =>
        ScalarAsync<string>(
            $"""
            SELECT CONCAT(
                N'Products ', (SELECT * FROM Products ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), NCHAR(10),
                N'Customers ', (SELECT * FROM Customers ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), NCHAR(10),
                N'Orders ', (SELECT * FROM Orders ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), NCHAR(10),
                N'OrderItems ', (SELECT * FROM OrderItems ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), NCHAR(10),
                N'StockMovements ', (SELECT * FROM StockMovements ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES))
            """);

    public async Task AssertStockMatchesHistoryAsync()
    {
        var wrongBalances = await QueryAsync(
            $"""
            SELECT CONCAT('produto ', p.Id, ': saldo ', p.StockQuantity, ', histórico ', h.Balance)
            FROM Products p
            CROSS APPLY (
                SELECT COALESCE(SUM(CAST(
                    CASE WHEN m.Type IN ('ManualIn', 'OrderReversal') THEN m.Quantity ELSE -m.Quantity END AS bigint)), 0)
                    AS Balance
                FROM StockMovements m
                WHERE m.ProductId = p.Id) h
            WHERE p.StockQuantity < 0 OR p.StockQuantity <> h.Balance
            """,
            reader => reader.GetString(0));
        var wrongOrders = await QueryAsync(
            $"""
            SELECT CONCAT('pedido ', o.Id, ' ', o.Status, ', produto ', COALESCE(i.ProductId, m.ProductId),
                ': baixa ', m.Removed, ' em ', m.Removals, ', estorno ', m.Restored, ' em ', m.Restorations)
            FROM Orders o
            CROSS APPLY (SELECT ProductId, Quantity FROM OrderItems WHERE OrderId = o.Id) i
            OUTER APPLY (
                SELECT
                    MAX(ProductId) AS ProductId,
                    COALESCE(SUM(CASE WHEN Type = 'OrderOut' THEN Quantity END), 0) AS Removed,
                    COUNT(CASE WHEN Type = 'OrderOut' THEN 1 END) AS Removals,
                    COALESCE(SUM(CASE WHEN Type = 'OrderReversal' THEN Quantity END), 0) AS Restored,
                    COUNT(CASE WHEN Type = 'OrderReversal' THEN 1 END) AS Restorations
                FROM StockMovements
                WHERE OrderId = o.Id AND ProductId = i.ProductId) m
            WHERE m.Removals <> CASE WHEN o.ConfirmedAt IS NULL THEN 0 ELSE 1 END
                OR m.Removed <> CASE WHEN o.ConfirmedAt IS NULL THEN 0 ELSE i.Quantity END
                OR m.Restorations <> CASE WHEN o.ConfirmedAt IS NULL OR o.CanceledAt IS NULL THEN 0 ELSE 1 END
                OR m.Restored <> CASE WHEN o.ConfirmedAt IS NULL OR o.CanceledAt IS NULL THEN 0 ELSE i.Quantity END
                OR o.Status <> CASE
                    WHEN o.CanceledAt IS NOT NULL THEN 'Canceled'
                    WHEN o.ConfirmedAt IS NOT NULL THEN 'Confirmed'
                    ELSE 'Pending' END
            """,
            reader => reader.GetString(0));

        Assert.Empty(wrongBalances);
        Assert.Empty(wrongOrders);
    }

    public Task<int> StockOfAsync(long productId) =>
        ScalarAsync<int>($"SELECT StockQuantity FROM Products WHERE Id = {productId}");

    public async Task<OrderRow> OrderAsync(long id) =>
        Assert.Single(await QueryAsync(
            $"SELECT Status, TotalAmount, ConfirmedAt, CanceledAt FROM Orders WHERE Id = {id}",
            reader => new OrderRow(
                reader.GetString(0),
                reader.GetDecimal(1),
                reader.IsDBNull(2) ? null : reader.GetDateTime(2),
                reader.IsDBNull(3) ? null : reader.GetDateTime(3))));

    public Task<List<MovementRow>> MovementsOfOrderAsync(long orderId) =>
        QueryAsync(
            $"SELECT ProductId, Type, Quantity, Reason FROM StockMovements WHERE OrderId = {orderId} ORDER BY Id",
            ReadMovement);

    public Task<List<MovementRow>> MovementsOfProductAsync(long productId) =>
        QueryAsync(
            $"SELECT ProductId, Type, Quantity, Reason FROM StockMovements WHERE ProductId = {productId} ORDER BY Id",
            ReadMovement);

    public Task FailMovementsAsync(string type, long productId) =>
        ExecuteAsync(
            $"""
            DECLARE @rule nvarchar(max) = CONCAT(
                N'ALTER TABLE StockMovements WITH NOCHECK ADD CONSTRAINT CK_StockMovements_ForcedFailure ',
                N'CHECK ([Type] <> ''', {type}, N''' OR [ProductId] <> ', {productId}, N')');
            EXEC (@rule);
            """);

    public Task AllowMovementsAsync() =>
        ExecuteAsync($"ALTER TABLE StockMovements DROP CONSTRAINT IF EXISTS CK_StockMovements_ForcedFailure");

    public async Task WaitUntilBlockedByAsync(SqlSession session)
    {
        using var deadline = new CancellationTokenSource(BlockingDeadline);

        while (await CountBlockedByAsync(session) == 0)
        {
            deadline.Token.ThrowIfCancellationRequested();
        }
    }

    public Task<SqlSession> OpenSessionAsync() => SqlSession.OpenAsync(connectionString);

    public async Task<int> ExecuteAsync(FormattableString sql)
    {
        await using var session = await OpenSessionAsync();

        return await session.ExecuteAsync(sql);
    }

    public async Task<T> ScalarAsync<T>(FormattableString sql) =>
        Assert.Single(await QueryAsync(sql, reader => reader.GetFieldValue<T>(0)));

    public async Task<List<T>> QueryAsync<T>(FormattableString sql, Func<SqlDataReader, T> read)
    {
        await using var session = await OpenSessionAsync();

        return await session.QueryAsync(sql, read);
    }

    private static MovementRow ReadMovement(SqlDataReader reader) =>
        new(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetInt32(2),
            reader.IsDBNull(3) ? null : reader.GetString(3));

    private Task<int> CountBlockedByAsync(SqlSession session) =>
        ScalarAsync<int>(
            $"SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = {session.ServerProcessId}");
}
