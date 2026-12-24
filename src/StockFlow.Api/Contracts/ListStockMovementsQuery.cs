using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.DTOs;
using StockFlow.Domain.Enums;

namespace StockFlow.Api.Contracts;

public sealed class ListStockMovementsQuery : DateRangeQuery
{
    [FromQuery(Name = "productId")]
    [PositiveId]
    public long? ProductId { get; init; }

    [FromQuery(Name = "type")]
    public StockMovementType? Type { get; init; }

    public StockMovementFilter ToFilter() => new(ProductId, Type, From, To);
}
