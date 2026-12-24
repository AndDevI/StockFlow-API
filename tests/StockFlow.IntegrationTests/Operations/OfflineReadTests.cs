using Microsoft.Data.SqlClient;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Operations;

public sealed class OfflineReadTests
{
    [Fact]
    public async Task List_DatabaseUnavailable_HidesTheCauseAndLogsItOnce()
    {
        await using var api = new ApiFactory(ApiFactory.OfflineConnectionString);
        var problem = (await new StockFlowClient(api.CreateClient()).GetAsync("/products"))
            .ReadProblem(500, "internal_error");
        var failure = api.Logs.SingleEvent("UnhandledException");

        Assert.IsType<SqlException>(failure.Exception);
        Assert.Equal(problem.TraceId, failure.FieldValue("TraceId"));
    }
}
