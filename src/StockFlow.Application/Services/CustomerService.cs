using Microsoft.Extensions.Logging;
using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Interfaces;
using StockFlow.Application.Logging;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Services;

public sealed class CustomerService(
    ICustomerStore customers,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<CustomerService> logger)
{
    public async Task<CustomerDto> CreateAsync(CustomerInput input, CancellationToken cancellationToken)
    {
        var customer = Customer.Create(ToDetails(input), timeProvider.GetUtcNow().UtcDateTime);

        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.CustomerCreated(customer.Id);

        return CustomerDto.FromEntity(customer);
    }

    public async Task<CustomerDto> UpdateAsync(long id, CustomerInput input, CancellationToken cancellationToken)
    {
        var details = ToDetails(input);
        var customer = await GetTrackedAsync(id, cancellationToken);

        customer.ChangeDetails(details, timeProvider.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.CustomerUpdated(customer.Id);

        return CustomerDto.FromEntity(customer);
    }

    public async Task<CustomerDto> ChangeStatusAsync(long id, bool isActive, CancellationToken cancellationToken)
    {
        var customer = await GetTrackedAsync(id, cancellationToken);

        if (customer.ChangeStatus(isActive, timeProvider.GetUtcNow().UtcDateTime))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            logger.CustomerStatusChanged(customer.Id, customer.IsActive);
        }

        return CustomerDto.FromEntity(customer);
    }

    public async Task<CustomerDto> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        await customers.GetByIdAsync(id, cancellationToken) ?? throw NotFoundException.Customer(id);

    public Task<PagedResult<CustomerDto>> ListAsync(
        CustomerFilter filter,
        PageRequest page,
        CancellationToken cancellationToken) =>
        customers.ListAsync(filter, page, cancellationToken);

    private static CustomerDetails ToDetails(CustomerInput input) =>
        CustomerDetails.Create(
            name: input.Name,
            email: input.Email,
            zipCode: input.ZipCode,
            street: input.Street,
            number: input.Number,
            city: input.City,
            state: input.State);

    private async Task<Customer> GetTrackedAsync(long id, CancellationToken cancellationToken) =>
        await customers.GetTrackedByIdAsync(id, cancellationToken) ?? throw NotFoundException.Customer(id);
}
