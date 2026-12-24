using StockFlow.Application.DTOs;

namespace StockFlow.Application.Interfaces;

public interface IAddressLookup
{
    Task<AddressDto?> FindByZipCodeAsync(string zipCode, CancellationToken cancellationToken);
}
