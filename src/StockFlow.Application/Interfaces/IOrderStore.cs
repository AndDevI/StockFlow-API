using StockFlow.Application.DTOs;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Interfaces;

public interface IOrderStore
{
    void Add(Order order);

    Task<Order?> GetTrackedWithItemsAsync(long id, CancellationToken cancellationToken);

    Task<OrderDto?> GetByIdAsync(long id, CancellationToken cancellationToken);

    Task<PagedResult<OrderSummaryDto>> ListAsync(OrderFilter filter, PageRequest page, CancellationToken cancellationToken);
}
