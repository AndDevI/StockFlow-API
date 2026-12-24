using StockFlow.Application.DTOs;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Interfaces;

public interface ICustomerStore
{
    void Add(Customer customer);

    Task<Customer?> GetTrackedByIdAsync(long id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(long id, CancellationToken cancellationToken);

    Task<CustomerDto?> GetByIdAsync(long id, CancellationToken cancellationToken);

    Task<PagedResult<CustomerDto>> ListAsync(CustomerFilter filter, PageRequest page, CancellationToken cancellationToken);
}
