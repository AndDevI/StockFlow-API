using System.Diagnostics;
using System.Net;
using Microsoft.Data.SqlClient;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Operations;

public sealed class OfflineHealthTests
{
    private static readonly TimeSpan ReadinessLimit = TimeSpan.FromSeconds(7);

    [Fact]
    public async Task Health_DatabaseUnavailable_FailsOnlyTheReadinessAndLogsTheCause()
    {
        await using var api = new ApiFactory(ApiFactory.OfflineConnectionString);
        var client = new StockFlowClient(api.CreateClient());

        (await client.GetRootAsync("/health")).AssertPlainText(HttpStatusCode.OK, "Healthy");

        var startedAt = Stopwatch.GetTimestamp();

        (await client.GetRootAsync("/health/ready")).AssertPlainText(HttpStatusCode.ServiceUnavailable, "Unhealthy");

        Assert.InRange(Stopwatch.GetElapsedTime(startedAt), TimeSpan.Zero, ReadinessLimit);
        Assert.Contains(api.Logs.Records, record => record.Exception is SqlException);
        Assert.DoesNotContain("ficticia", api.Logs.TextWithoutRequestPath, StringComparison.Ordinal);
    }
}
