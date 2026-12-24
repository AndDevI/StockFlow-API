using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Api.Configuration;

public sealed class DatabaseHealthCheck(StockFlowDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1", cancellationToken);

        return HealthCheckResult.Healthy();
    }
}
