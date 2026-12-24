using StockFlow.Domain.Enums;

namespace StockFlow.Application.DTOs;

public sealed record OrderFilter(long? CustomerId, OrderStatus? Status, DateTime? From, DateTime? To);
