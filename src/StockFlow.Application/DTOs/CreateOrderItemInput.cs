namespace StockFlow.Application.DTOs;

public sealed record CreateOrderItemInput(long ProductId, int Quantity);
