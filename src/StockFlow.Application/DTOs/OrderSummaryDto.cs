using StockFlow.Domain.Enums;

namespace StockFlow.Application.DTOs;

public sealed record OrderSummaryDto(
    long Id,
    long CustomerId,
    OrderStatus Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime? ConfirmedAt,
    DateTime? CanceledAt);
