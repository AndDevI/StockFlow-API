using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Persistence.Stores;

public sealed class CustomerStore(StockFlowDbContext context) : ICustomerStore
{
    private static readonly Expression<Func<Customer, CustomerDto>> Projection = customer => new CustomerDto(
        customer.Id,
        customer.Name,
        customer.Email,
        customer.IsActive,
        customer.ZipCode,
        customer.Street,
        customer.Number,
        customer.City,
        customer.State,
        customer.CreatedAt,
        customer.UpdatedAt);

    public void Add(Customer customer) => context.Customers.Add(customer);

    public Task<Customer?> GetTrackedByIdAsync(long id, CancellationToken cancellationToken) =>
        context.Customers.SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(long id, CancellationToken cancellationToken) =>
        context.Customers.AnyAsync(customer => customer.Id == id, cancellationToken);

    public Task<CustomerDto?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        context.Customers.Where(customer => customer.Id == id).Select(Projection).SingleOrDefaultAsync(cancellationToken);

    public Task<PagedResult<CustomerDto>> ListAsync(
        CustomerFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        IQueryable<Customer> query = context.Customers;

        if (filter.Name is not null)
        {
            query = query.Where(customer => customer.Name.Contains(filter.Name));
        }

        if (filter.IsActive is not null)
        {
            query = query.Where(customer => customer.IsActive == filter.IsActive);
        }

        return query
            .OrderBy(customer => customer.Id)
            .Select(Projection)
            .ToPagedResultAsync(page, cancellationToken);
    }
}
