using StockFlow.Application.DTOs;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Interfaces;

public interface IStockMovementStore
{
    void AddRange(IEnumerable<StockMovement> movements);

    Task<StockMovementDto?> GetByIdAsync(long id, CancellationToken cancellationToken);

    Task<PagedResult<StockMovementDto>> ListAsync(
        StockMovementFilter filter,
        PageRequest page,
        CancellationToken cancellationToken);
}
