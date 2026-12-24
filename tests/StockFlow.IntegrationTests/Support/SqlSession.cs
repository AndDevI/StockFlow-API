using System.Globalization;
using Microsoft.Data.SqlClient;

namespace StockFlow.IntegrationTests.Support;

internal sealed class SqlSession : IAsyncDisposable
{
    private readonly SqlConnection _connection;

    private SqlSession(string connectionString)
    {
        _connection = new SqlConnection(connectionString);
    }

    public int ServerProcessId => _connection.ServerProcessId;

    public static async Task<SqlSession> OpenAsync(string connectionString)
    {
        var session = new SqlSession(connectionString);

        await session._connection.OpenAsync();

        return session;
    }

    public async Task<int> ExecuteAsync(FormattableString sql)
    {
        await using var command = CreateCommand(sql);

        return await command.ExecuteNonQueryAsync();
    }

    public async Task<List<T>> QueryAsync<T>(FormattableString sql, Func<SqlDataReader, T> read)
    {
        await using var command = CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<T>();

        while (await reader.ReadAsync())
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    private SqlCommand CreateCommand(FormattableString sql)
    {
        var command = _connection.CreateCommand();
        var names = sql.GetArguments()
            .Select((value, index) => command.Parameters.AddWithValue($"@p{index}", value ?? DBNull.Value).ParameterName)
            .ToArray<object>();

        command.CommandText = string.Format(CultureInfo.InvariantCulture, sql.Format, names);

        return command;
    }
}
