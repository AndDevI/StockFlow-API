namespace StockFlow.Application.DTOs;

public sealed record OrderItemDto(long ProductId, int Quantity, decimal UnitPrice);
