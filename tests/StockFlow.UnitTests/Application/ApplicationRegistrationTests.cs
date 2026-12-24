using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application;
using StockFlow.Application.Services;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Application;

public sealed class ApplicationRegistrationTests
{
    [Fact]
    public void AddApplication_EveryService_IsScoped()
    {
        var services = new ServiceCollection().AddApplication();

        Type[] expected =
        [
            typeof(ProductService),
            typeof(CustomerService),
            typeof(OrderService),
            typeof(StockMovementService),
            typeof(AddressService)
        ];

        Assert.All(expected, type => Assert.Equal(
            ServiceLifetime.Scoped,
            Assert.Single(services, service => service.ServiceType == type).Lifetime));
        Assert.Same(
            TimeProvider.System,
            Assert.Single(services, service => service.ServiceType == typeof(TimeProvider)).ImplementationInstance);
    }

    [Fact]
    public void AddApplication_ExistingTimeProvider_IsPreserved()
    {
        var timeProvider = new FixedTimeProvider(TestData.CreatedAt);

        var services = new ServiceCollection().AddSingleton<TimeProvider>(timeProvider).AddApplication();

        Assert.Same(
            timeProvider,
            Assert.Single(services, service => service.ServiceType == typeof(TimeProvider)).ImplementationInstance);
    }
}
