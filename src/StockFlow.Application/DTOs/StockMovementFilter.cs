using StockFlow.Domain.Enums;

namespace StockFlow.Application.DTOs;

public sealed record StockMovementFilter(
    long? ProductId,
    StockMovementType? Type,
    DateTime? From,
    DateTime? To);
