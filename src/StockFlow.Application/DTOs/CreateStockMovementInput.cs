using StockFlow.Domain.Enums;

namespace StockFlow.Application.DTOs;

public sealed record CreateStockMovementInput(
    long ProductId,
    StockMovementType Type,
    int Quantity,
    string Reason);
