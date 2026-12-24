using Microsoft.EntityFrameworkCore;
using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Persistence.Stores;

public sealed class OrderStore(StockFlowDbContext context) : IOrderStore
{
    public void Add(Order order) => context.Orders.Add(order);

    public Task<Order?> GetTrackedWithItemsAsync(long id, CancellationToken cancellationToken) =>
        context.Orders
            .Include(order => order.Items)
            .SingleOrDefaultAsync(order => order.Id == id, cancellationToken);

    public Task<OrderDto?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        context.Orders
            .Where(order => order.Id == id)
            .Select(order => new OrderDto(
                order.Id,
                order.CustomerId,
                order.Status,
                order.TotalAmount,
                order.CreatedAt,
                order.ConfirmedAt,
                order.CanceledAt,
                order.Items
                    .OrderBy(item => item.Id)
                    .Select(item => new OrderItemDto(item.ProductId, item.Quantity, item.UnitPrice))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PagedResult<OrderSummaryDto>> ListAsync(
        OrderFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        IQueryable<Order> query = context.Orders;

        if (filter.CustomerId is not null)
        {
            query = query.Where(order => order.CustomerId == filter.CustomerId);
        }

        if (filter.Status is not null)
        {
            query = query.Where(order => order.Status == filter.Status);
        }

        if (filter.From is not null)
        {
            query = query.Where(order => order.CreatedAt >= filter.From);
        }

        if (filter.To is not null)
        {
            query = query.Where(order => order.CreatedAt < filter.To);
        }

        return query
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Select(order => new OrderSummaryDto(
                order.Id,
                order.CustomerId,
                order.Status,
                order.TotalAmount,
                order.CreatedAt,
                order.ConfirmedAt,
                order.CanceledAt))
            .ToPagedResultAsync(page, cancellationToken);
    }
}
