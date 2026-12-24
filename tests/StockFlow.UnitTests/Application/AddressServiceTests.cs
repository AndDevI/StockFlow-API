using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Services;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Application;

public sealed class AddressServiceTests
{
    [Theory]
    [InlineData("01001000")]
    [InlineData("01001-000")]
    public async Task GetByZipCodeAsync_ValidZipCode_SendsNormalizedValue(string zipCode)
    {
        using var cancellation = new CancellationTokenSource();
        var address = new AddressDto("01001000", "Rua Fictícia", "Centro", "São Paulo", "SP");
        var lookup = new FakeAddressLookup(() => address);

        var result = await new AddressService(lookup).GetByZipCodeAsync(zipCode, cancellation.Token);

        Assert.Same(address, result);
        Assert.Equal(["01001000"], lookup.ReceivedZipCodes);
        Assert.Equal(cancellation.Token, lookup.ReceivedToken);
    }

    [Theory]
    [InlineData("0100100")]
    [InlineData("010010000")]
    [InlineData("0100-1000")]
    [InlineData("abcdefgh")]
    public async Task GetByZipCodeAsync_InvalidZipCode_DoesNotCallProvider(string zipCode)
    {
        var lookup = new FakeAddressLookup(() => null);

        var exception = await Assert.ThrowsAsync<DomainValidationException>(
            () => new AddressService(lookup).GetByZipCodeAsync(zipCode, CancellationToken.None));

        Assert.Equal("zipCode", exception.Field);
        Assert.Empty(lookup.ReceivedZipCodes);
    }

    [Fact]
    public async Task GetByZipCodeAsync_UnknownZipCode_IsNotFound()
    {
        var service = new AddressService(new FakeAddressLookup(() => null));

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => service.GetByZipCodeAsync("99999999", CancellationToken.None));

        Assert.Equal("zip_code_not_found", exception.Code);
    }

    [Fact]
    public async Task GetByZipCodeAsync_ProviderFailure_IsPropagated()
    {
        await AssertPropagatedAsync(new ExternalServiceException("Falha no provedor."), "address_provider_error");
        await AssertPropagatedAsync(
            new ExternalServiceTimeoutException("Tempo esgotado no provedor."),
            "address_provider_timeout");
    }

    [Fact]
    public async Task GetByZipCodeAsync_CallerCancellation_IsNotConvertedToTimeout()
    {
        var service = new AddressService(new FakeAddressLookup(() => throw new OperationCanceledException()));

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => service.GetByZipCodeAsync("01001000", CancellationToken.None));
    }

    private static async Task AssertPropagatedAsync(AppException failure, string code)
    {
        var service = new AddressService(new FakeAddressLookup(() => throw failure));

        var exception = await Assert.ThrowsAnyAsync<AppException>(
            () => service.GetByZipCodeAsync("01001000", CancellationToken.None));

        Assert.Same(failure, exception);
        Assert.Equal(code, exception.Code);
    }
}
