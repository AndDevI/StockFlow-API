using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;

namespace StockFlow.UnitTests.Support;

internal sealed class FakeAddressLookup(Func<AddressDto?> respond) : IAddressLookup
{
    public List<string> ReceivedZipCodes { get; } = [];

    public CancellationToken ReceivedToken { get; private set; }

    public Task<AddressDto?> FindByZipCodeAsync(string zipCode, CancellationToken cancellationToken)
    {
        ReceivedZipCodes.Add(zipCode);
        ReceivedToken = cancellationToken;

        return Task.FromResult(respond());
    }
}
