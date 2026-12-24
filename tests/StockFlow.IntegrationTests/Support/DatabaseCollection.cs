namespace StockFlow.IntegrationTests.Support;

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "SQL Server";
}
