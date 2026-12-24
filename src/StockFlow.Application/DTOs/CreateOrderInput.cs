namespace StockFlow.Application.DTOs;

public sealed record CreateOrderInput(long CustomerId, IReadOnlyList<CreateOrderItemInput> Items);
