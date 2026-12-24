using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.DTOs;

public sealed record OrderDto(
    long Id,
    long CustomerId,
    OrderStatus Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime? ConfirmedAt,
    DateTime? CanceledAt,
    IReadOnlyList<OrderItemDto> Items)
{
    public static OrderDto FromEntity(Order order) =>
        new(
            Id: order.Id,
            CustomerId: order.CustomerId,
            Status: order.Status,
            TotalAmount: order.TotalAmount,
            CreatedAt: order.CreatedAt,
            ConfirmedAt: order.ConfirmedAt,
            CanceledAt: order.CanceledAt,
            Items: order.Items
                .OrderBy(item => item.Id)
                .Select(item => new OrderItemDto(item.ProductId, item.Quantity, item.UnitPrice))
                .ToList());
}
