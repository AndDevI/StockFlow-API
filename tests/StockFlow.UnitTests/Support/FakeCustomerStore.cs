using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.UnitTests.Support;

internal sealed class FakeCustomerStore(FakeDatabase database) : ICustomerStore
{
    public CustomerFilter? ReceivedFilter { get; private set; }

    public PagedResult<CustomerDto> Page { get; } = new([], 2, 30, 31);

    public void Add(Customer customer) => database.Track(database.Customers, customer);

    public Task<Customer?> GetTrackedByIdAsync(long id, CancellationToken cancellationToken) =>
        database.QueryAsync(Find(id), cancellationToken);

    public Task<bool> ExistsAsync(long id, CancellationToken cancellationToken) =>
        database.QueryAsync(Find(id) is not null, cancellationToken);

    public Task<CustomerDto?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        database.QueryAsync(Find(id) is { } customer ? CustomerDto.FromEntity(customer) : null, cancellationToken);

    public Task<PagedResult<CustomerDto>> ListAsync(
        CustomerFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        Assert.Equal(new PageRequest(2, 30), page);
        ReceivedFilter = filter;

        return database.QueryAsync(Page, cancellationToken);
    }

    private Customer? Find(long id) => database.Customers.SingleOrDefault(customer => customer.Id == id);
}
