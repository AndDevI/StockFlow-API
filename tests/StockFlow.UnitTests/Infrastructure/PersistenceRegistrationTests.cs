using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.UnitTests.Infrastructure;

public sealed class PersistenceRegistrationTests
{
    [Fact]
    public void AddInfrastructure_FailuresLoggedByTheApi_AreIgnoredByTheContext()
    {
        using var provider = BuildProvider();

        var warnings = provider
            .GetRequiredService<DbContextOptions<StockFlowDbContext>>()
            .GetExtension<CoreOptionsExtension>()
            .WarningsConfiguration;

        Assert.Equal(WarningBehavior.Ignore, warnings.GetBehavior(CoreEventId.SaveChangesFailed));
        Assert.Equal(WarningBehavior.Ignore, warnings.GetBehavior(CoreEventId.QueryIterationFailed));
    }

    [Fact]
    public void AddInfrastructure_Context_UsesTheDefaultConnection()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var database = scope.ServiceProvider.GetRequiredService<StockFlowDbContext>().Database;

        Assert.Equal("Inexistente", database.GetDbConnection().Database);
    }

    private static ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=127.0.0.1,1;Database=Inexistente"
            })
            .Build();

        return new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddLogging()
            .AddInfrastructure()
            .BuildServiceProvider();
    }
}
