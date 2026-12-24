using Microsoft.Extensions.Logging;
using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Interfaces;
using StockFlow.Application.Logging;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Services;

public sealed class OrderService(
    IOrderStore orders,
    ICustomerStore customers,
    IProductStore products,
    IStockMovementStore movements,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<OrderService> logger)
{
    public async Task<OrderDto> CreateAsync(CreateOrderInput input, CancellationToken cancellationToken)
    {
        var lines = input.Items.Select(item => new OrderLine(item.ProductId, item.Quantity)).ToList();

        Order.ValidateLines(lines);

        var customer = await GetTrackedCustomerAsync(input.CustomerId, cancellationToken);
        var requestedProducts = await GetTrackedProductsAsync(
            lines.Select(line => line.ProductId).ToList(),
            cancellationToken);
        var order = Order.Create(customer, requestedProducts, lines, timeProvider.GetUtcNow().UtcDateTime);

        orders.Add(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.OrderCreated(order.Id, order.CustomerId, order.Items.Count, order.TotalAmount);

        return OrderDto.FromEntity(order);
    }

    public async Task<OrderDto> ConfirmAsync(long id, CancellationToken cancellationToken)
    {
        var order = await GetTrackedOrderAsync(id, cancellationToken);
        var customer = await GetTrackedCustomerAsync(order.CustomerId, cancellationToken);
        var orderProducts = await GetTrackedProductsAsync(ProductIdsOf(order), cancellationToken);

        movements.AddRange(order.Confirm(customer, orderProducts, timeProvider.GetUtcNow().UtcDateTime));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.OrderConfirmed(order.Id, order.Items.Count, order.TotalAmount);

        return OrderDto.FromEntity(order);
    }

    public async Task<OrderDto> CancelAsync(long id, CancellationToken cancellationToken)
    {
        var order = await GetTrackedOrderAsync(id, cancellationToken);
        var orderProducts = await GetTrackedProductsAsync(ProductIdsOf(order), cancellationToken);
        var previousStatus = order.Status;
        var reversals = order.Cancel(orderProducts, timeProvider.GetUtcNow().UtcDateTime);

        movements.AddRange(reversals);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.OrderCanceled(order.Id, previousStatus, reversals.Count);

        return OrderDto.FromEntity(order);
    }

    public async Task<OrderDto> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        await orders.GetByIdAsync(id, cancellationToken) ?? throw NotFoundException.Order(id);

    public Task<PagedResult<OrderSummaryDto>> ListAsync(
        OrderFilter filter,
        PageRequest page,
        CancellationToken cancellationToken) =>
        orders.ListAsync(filter, page, cancellationToken);

    public async Task<PagedResult<OrderSummaryDto>> ListByCustomerAsync(
        long customerId,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        if (!await customers.ExistsAsync(customerId, cancellationToken))
        {
            throw NotFoundException.Customer(customerId);
        }

        return await orders.ListAsync(new OrderFilter(customerId, null, null, null), page, cancellationToken);
    }

    private static List<long> ProductIdsOf(Order order) => order.Items.Select(item => item.ProductId).ToList();

    private async Task<Order> GetTrackedOrderAsync(long id, CancellationToken cancellationToken) =>
        await orders.GetTrackedWithItemsAsync(id, cancellationToken) ?? throw NotFoundException.Order(id);

    private async Task<Customer> GetTrackedCustomerAsync(long id, CancellationToken cancellationToken) =>
        await customers.GetTrackedByIdAsync(id, cancellationToken) ?? throw NotFoundException.Customer(id);

    private async Task<IReadOnlyList<Product>> GetTrackedProductsAsync(
        List<long> ids,
        CancellationToken cancellationToken)
    {
        var found = await products.GetTrackedByIdsAsync(ids, cancellationToken);
        var missingIds = ids.Except(found.Select(product => product.Id)).ToList();

        return missingIds.Count == 0 ? found : throw NotFoundException.Product(missingIds[0]);
    }
}
