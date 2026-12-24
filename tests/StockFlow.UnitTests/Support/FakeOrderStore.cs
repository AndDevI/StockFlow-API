using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.UnitTests.Support;

internal sealed class FakeOrderStore(FakeDatabase database) : IOrderStore
{
    public OrderFilter? ReceivedFilter { get; private set; }

    public PagedResult<OrderSummaryDto> Page { get; } = new([], 2, 30, 31);

    public void Add(Order order) => database.Track(database.Orders, order);

    public Task<Order?> GetTrackedWithItemsAsync(long id, CancellationToken cancellationToken) =>
        database.QueryAsync(Find(id), cancellationToken);

    public Task<OrderDto?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        database.QueryAsync(Find(id) is { } order ? OrderDto.FromEntity(order) : null, cancellationToken);

    public Task<PagedResult<OrderSummaryDto>> ListAsync(
        OrderFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        Assert.Equal(new PageRequest(2, 30), page);
        ReceivedFilter = filter;

        return database.QueryAsync(Page, cancellationToken);
    }

    private Order? Find(long id) => database.Orders.SingleOrDefault(order => order.Id == id);
}
