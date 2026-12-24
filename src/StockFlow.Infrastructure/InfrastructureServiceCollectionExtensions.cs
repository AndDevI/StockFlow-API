using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StockFlow.Application.Interfaces;
using StockFlow.Infrastructure.Integrations;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Stores;

namespace StockFlow.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public const string ConnectionStringName = "DefaultConnection";

    private const int CommandTimeoutInSeconds = 15;
    private const int AddressResponseMaxBytes = 65_536;

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddPersistence();
        services.AddAddressLookup();

        return services;
    }

    private static void AddPersistence(this IServiceCollection services)
    {
        services.AddDbContext<StockFlowDbContext>((provider, options) => options
            .UseSqlServer(
                provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName),
                sqlServer => sqlServer.CommandTimeout(CommandTimeoutInSeconds))
            .ConfigureWarnings(warnings => warnings
                .Ignore(CoreEventId.SaveChangesFailed, CoreEventId.QueryIterationFailed)
                .Log((RelationalEventId.CommandError, LogLevel.Debug))));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IProductStore, ProductStore>();
        services.AddScoped<ICustomerStore, CustomerStore>();
        services.AddScoped<IOrderStore, OrderStore>();
        services.AddScoped<IStockMovementStore, StockMovementStore>();
    }

    private static void AddAddressLookup(this IServiceCollection services)
    {
        services
            .AddOptions<ViaCepOptions>()
            .BindConfiguration(ViaCepOptions.SectionName)
            .Validate(
                options => options.Timeout > TimeSpan.Zero && options.Timeout <= ViaCepOptions.MaxTimeout,
                "ViaCep:Timeout deve ser maior que zero e de no máximo 30 segundos.")
            .ValidateOnStart();

        services
            .AddHttpClient<IAddressLookup, ViaCepAddressLookup>(
                ViaCepOptions.HttpClientName,
                (provider, client) =>
                {
                    client.BaseAddress = ViaCepOptions.BaseAddress;
                    client.Timeout = provider.GetRequiredService<IOptions<ViaCepOptions>>().Value.Timeout;
                    client.MaxResponseContentBufferSize = AddressResponseMaxBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false
            })
            .RemoveAllLoggers();
    }
}
