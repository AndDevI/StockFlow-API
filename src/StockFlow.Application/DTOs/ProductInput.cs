namespace StockFlow.Application.DTOs;

public sealed record ProductInput(string Sku, string Name, string? Description, decimal UnitPrice);
