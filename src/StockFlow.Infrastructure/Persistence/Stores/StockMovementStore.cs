using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Persistence.Stores;

public sealed class StockMovementStore(StockFlowDbContext context) : IStockMovementStore
{
    private static readonly Expression<Func<StockMovement, StockMovementDto>> Projection = movement =>
        new StockMovementDto(
            movement.Id,
            movement.ProductId,
            movement.OrderId,
            movement.Type,
            movement.Quantity,
            movement.Reason,
            movement.CreatedAt);

    public void AddRange(IEnumerable<StockMovement> movements) => context.StockMovements.AddRange(movements);

    public Task<StockMovementDto?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        context.StockMovements
            .Where(movement => movement.Id == id)
            .Select(Projection)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PagedResult<StockMovementDto>> ListAsync(
        StockMovementFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        IQueryable<StockMovement> query = context.StockMovements;

        if (filter.ProductId is not null)
        {
            query = query.Where(movement => movement.ProductId == filter.ProductId);
        }

        if (filter.Type is not null)
        {
            query = query.Where(movement => movement.Type == filter.Type);
        }

        if (filter.From is not null)
        {
            query = query.Where(movement => movement.CreatedAt >= filter.From);
        }

        if (filter.To is not null)
        {
            query = query.Where(movement => movement.CreatedAt < filter.To);
        }

        return query
            .OrderByDescending(movement => movement.CreatedAt)
            .ThenByDescending(movement => movement.Id)
            .Select(Projection)
            .ToPagedResultAsync(page, cancellationToken);
    }
}
