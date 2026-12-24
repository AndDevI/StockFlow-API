using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Validation;

namespace StockFlow.Application.Services;

public sealed class AddressService(IAddressLookup addressLookup)
{
    public async Task<AddressDto> GetByZipCodeAsync(string zipCode, CancellationToken cancellationToken) =>
        await addressLookup.FindByZipCodeAsync(ZipCodeRules.Normalize(zipCode), cancellationToken)
            ?? throw NotFoundException.ZipCode();
}
