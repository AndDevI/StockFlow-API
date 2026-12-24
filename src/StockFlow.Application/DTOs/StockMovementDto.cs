using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.DTOs;

public sealed record StockMovementDto(
    long Id,
    long ProductId,
    long? OrderId,
    StockMovementType Type,
    int Quantity,
    string? Reason,
    DateTime CreatedAt)
{
    public static StockMovementDto FromEntity(StockMovement movement) =>
        new(
            Id: movement.Id,
            ProductId: movement.ProductId,
            OrderId: movement.OrderId,
            Type: movement.Type,
            Quantity: movement.Quantity,
            Reason: movement.Reason,
            CreatedAt: movement.CreatedAt);
}
