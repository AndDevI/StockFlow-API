using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using StockFlow.Application.Interfaces;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Integrations;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Infrastructure;

public sealed class AddressLookupRegistrationTests
{
    [Fact]
    public void AddInfrastructure_AddressClient_HasFixedAddressAndLimits()
    {
        using var provider = BuildProvider("00:00:02");

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ViaCepOptions.HttpClientName);

        Assert.Equal(new Uri("https://viacep.com.br/"), client.BaseAddress);
        Assert.Equal(TimeSpan.FromSeconds(2), client.Timeout);
        Assert.Equal(65_536, client.MaxResponseContentBufferSize);
        Assert.IsType<ViaCepAddressLookup>(provider.GetRequiredService<IAddressLookup>());
    }

    [Fact]
    public void AddInfrastructure_WithoutConfiguredTimeout_UsesFiveSeconds()
    {
        using var provider = BuildProvider(timeout: null);

        Assert.Equal(TimeSpan.FromSeconds(5), provider.GetRequiredService<IOptions<ViaCepOptions>>().Value.Timeout);
    }

    [Fact]
    public void AddInfrastructure_AddressClient_DoesNotFollowRedirectsNorKeepCookies()
    {
        using var provider = BuildProvider(timeout: null);

        var handler = Assert.IsAssignableFrom<HttpMessageHandler>(
            provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ViaCepOptions.HttpClientName));

        while (handler is DelegatingHandler { InnerHandler: { } inner })
        {
            handler = inner;
        }

        var primary = Assert.IsType<SocketsHttpHandler>(handler);

        Assert.False(primary.AllowAutoRedirect);
        Assert.False(primary.UseCookies);
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("00:00:31")]
    public void AddInfrastructure_TimeoutOutOfRange_IsRejected(string timeout)
    {
        using var provider = BuildProvider(timeout);

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<ViaCepOptions>>().Value);
    }

    private static ServiceProvider BuildProvider(string? timeout)
    {
        Dictionary<string, string?> settings = timeout is null ? [] : new() { ["ViaCep:Timeout"] = timeout };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddLogging()
            .AddInfrastructure()
            .BuildServiceProvider();
    }
}
