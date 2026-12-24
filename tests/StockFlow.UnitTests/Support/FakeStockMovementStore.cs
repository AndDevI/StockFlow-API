using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.UnitTests.Support;

internal sealed class FakeStockMovementStore(FakeDatabase database) : IStockMovementStore
{
    public StockMovementFilter? ReceivedFilter { get; private set; }

    public PagedResult<StockMovementDto> Page { get; } = new([], 2, 30, 31);

    public void AddRange(IEnumerable<StockMovement> movements)
    {
        foreach (var movement in movements)
        {
            database.Track(database.Movements, movement);
        }
    }

    public Task<StockMovementDto?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        var movement = database.Movements.SingleOrDefault(movement => movement.Id == id);

        return database.QueryAsync(
            movement is null ? null : StockMovementDto.FromEntity(movement),
            cancellationToken);
    }

    public Task<PagedResult<StockMovementDto>> ListAsync(
        StockMovementFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        Assert.Equal(new PageRequest(2, 30), page);
        ReceivedFilter = filter;

        return database.QueryAsync(Page, cancellationToken);
    }
}
