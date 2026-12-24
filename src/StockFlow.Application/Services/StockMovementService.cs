using Microsoft.Extensions.Logging;
using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Interfaces;
using StockFlow.Application.Logging;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.Services;

public sealed class StockMovementService(
    IStockMovementStore movements,
    IProductStore products,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<StockMovementService> logger)
{
    public async Task<StockMovementDto> CreateAsync(
        CreateStockMovementInput input,
        CancellationToken cancellationToken)
    {
        StockMovement.ValidateManual(input.Type, input.Quantity, input.Reason);

        var product = await products.GetTrackedByIdAsync(input.ProductId, cancellationToken)
            ?? throw NotFoundException.Product(input.ProductId);
        var occurredAt = timeProvider.GetUtcNow().UtcDateTime;
        var movement = input.Type == StockMovementType.ManualIn
            ? product.AddStock(input.Quantity, input.Reason, occurredAt)
            : product.RemoveStock(input.Quantity, input.Reason, occurredAt);

        movements.AddRange([movement]);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.StockMovementRegistered(
            movement.Id,
            movement.ProductId,
            movement.Type,
            movement.Quantity,
            product.StockQuantity);

        return StockMovementDto.FromEntity(movement);
    }

    public async Task<StockMovementDto> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        await movements.GetByIdAsync(id, cancellationToken) ?? throw NotFoundException.StockMovement(id);

    public Task<PagedResult<StockMovementDto>> ListAsync(
        StockMovementFilter filter,
        PageRequest page,
        CancellationToken cancellationToken) =>
        movements.ListAsync(filter, page, cancellationToken);
}
