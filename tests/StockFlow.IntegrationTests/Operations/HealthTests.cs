using System.Net;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Operations;

public sealed class HealthTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    public async Task Health_DatabaseAvailable_IsHealthy(string path) =>
        (await Client.GetRootAsync(path)).AssertPlainText(HttpStatusCode.OK, "Healthy");
}
