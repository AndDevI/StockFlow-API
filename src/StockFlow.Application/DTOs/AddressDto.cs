namespace StockFlow.Application.DTOs;

public sealed record AddressDto(
    string ZipCode,
    string? Street,
    string? Neighborhood,
    string City,
    string State);
