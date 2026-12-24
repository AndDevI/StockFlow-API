namespace StockFlow.Domain.Entities;

public sealed record OrderLine(long ProductId, int Quantity);
