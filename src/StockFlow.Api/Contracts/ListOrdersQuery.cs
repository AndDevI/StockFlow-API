using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.DTOs;
using StockFlow.Domain.Enums;

namespace StockFlow.Api.Contracts;

public sealed class ListOrdersQuery : DateRangeQuery
{
    [FromQuery(Name = "customerId")]
    [PositiveId]
    public long? CustomerId { get; init; }

    [FromQuery(Name = "status")]
    public OrderStatus? Status { get; init; }

    public OrderFilter ToFilter() => new(CustomerId, Status, From, To);
}
