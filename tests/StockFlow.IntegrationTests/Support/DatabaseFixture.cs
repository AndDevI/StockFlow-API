namespace StockFlow.IntegrationTests.Support;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly string _connectionString = TestDatabase.ReadConnectionString();

    public DatabaseFixture()
    {
        Api = new ApiFactory(_connectionString);
        Database = new DatabaseProbe(_connectionString);
    }

    internal ApiFactory Api { get; }

    internal DatabaseProbe Database { get; }

    public Task InitializeAsync() => TestDatabase.RecreateAsync(Api.Services);

    public async Task DisposeAsync() => await Api.DisposeAsync();
}
