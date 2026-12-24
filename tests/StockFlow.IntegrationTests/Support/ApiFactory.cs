using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StockFlow.Infrastructure.Integrations;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.IntegrationTests.Support;

public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public const string OfflineConnectionString =
        "Server=127.0.0.1,1;Database=StockFlow_Offline_Tests;User Id=ninguem;Password=ficticia;Connect Timeout=5";

    internal string EnvironmentName { get; init; } = "Development";

    internal IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    internal ManualClock Clock { get; } = new();

    internal SaveCheckpoint Saves { get; } = new();

    internal StubAddressProvider AddressProvider { get; } = new();

    internal RecordedLogs Logs { get; } = new();

    internal void ResetDoubles()
    {
        Clock.Reset();
        Saves.Reset();
        AddressProvider.Reset();
        Logs.Clear();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);

        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.ConfigureDbContext<StockFlowDbContext>(options => options.AddInterceptors(Saves));
            services
                .AddHttpClient(ViaCepOptions.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => AddressProvider);
        });
    }
}
