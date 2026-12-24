namespace StockFlow.Application.DTOs;

public sealed record ProductFilter(string? Name, string? Sku, bool? IsActive);
