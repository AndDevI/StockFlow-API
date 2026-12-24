using System.Net;
using System.Net.Sockets;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Operations;

public sealed class StartupTests
{
    private const string Secret = "senha-ficticia";

    [Fact]
    public async Task Api_WithoutConnectionString_DoesNotStart()
    {
        await using var api = new ApiFactory("");
        var exception = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains("ConnectionStrings__DefaultConnection", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TestDatabase_WithoutConnectionString_ExplainsWhatToDefine(string? connectionString)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => TestDatabase.Validate(connectionString));

        Assert.Contains(TestDatabase.ConnectionStringVariable, exception.Message, StringComparison.Ordinal);
        Assert.Contains("_Tests", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Server=127.0.0.1,1;Password=" + Secret)]
    [InlineData("Server=127.0.0.1,1;Database=;Password=" + Secret)]
    [InlineData("Server=127.0.0.1,1;Database=StockFlow;Password=" + Secret)]
    [InlineData("Server=127.0.0.1,1;Database=StockFlow_Tests_prod;Password=" + Secret)]
    [InlineData("Server=127.0.0.1,1;Database=StockFlow_tests;Password=" + Secret)]
    [InlineData("Server=127.0.0.1,1;Database=StockFlow_Tests;Initial Catalog=master;Password=" + Secret)]
    [InlineData("Server=127.0.0.1,1;Database=StockFlow_Tests;Desconhecida=" + Secret)]
    public void TestDatabase_AnotherName_IsRefusedWithoutExposingTheSecret(string connectionString)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => TestDatabase.Validate(connectionString));

        Assert.DoesNotContain(Secret, exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TestDatabase_NameWithTheSuffix_IsAccepted()
    {
        const string connectionString = "Server=127.0.0.1,1;Database=StockFlow_Tests";

        Assert.Equal(connectionString, TestDatabase.Validate(connectionString));
    }

    [Fact]
    public async Task TestDatabase_EffectiveNameOfTheHost_IsRefusedBeforeConnecting()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);

        server.Start();

        var port = ((IPEndPoint)server.LocalEndpoint).Port;

        await using var api = new ApiFactory($"Server=127.0.0.1,{port};Database=StockFlow;Connect Timeout=1");
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => TestDatabase.RecreateAsync(api.Services));

        Assert.Contains("'StockFlow'", exception.Message, StringComparison.Ordinal);
        Assert.False(server.Pending());
    }
}
