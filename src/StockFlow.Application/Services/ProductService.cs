using Microsoft.Extensions.Logging;
using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Interfaces;
using StockFlow.Application.Logging;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Services;

public sealed class ProductService(
    IProductStore products,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<ProductService> logger)
{
    public async Task<ProductDto> CreateAsync(ProductInput input, CancellationToken cancellationToken)
    {
        var product = Product.Create(ToDetails(input), timeProvider.GetUtcNow().UtcDateTime);

        products.Add(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.ProductCreated(product.Id);

        return ProductDto.FromEntity(product);
    }

    public async Task<ProductDto> UpdateAsync(long id, ProductInput input, CancellationToken cancellationToken)
    {
        var details = ToDetails(input);
        var product = await GetTrackedAsync(id, cancellationToken);

        product.ChangeDetails(details, timeProvider.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.ProductUpdated(product.Id);

        return ProductDto.FromEntity(product);
    }

    public async Task<ProductDto> ChangeStatusAsync(long id, bool isActive, CancellationToken cancellationToken)
    {
        var product = await GetTrackedAsync(id, cancellationToken);

        if (product.ChangeStatus(isActive, timeProvider.GetUtcNow().UtcDateTime))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            logger.ProductStatusChanged(product.Id, product.IsActive);
        }

        return ProductDto.FromEntity(product);
    }

    public async Task<ProductDto> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        await products.GetByIdAsync(id, cancellationToken) ?? throw NotFoundException.Product(id);

    public Task<PagedResult<ProductDto>> ListAsync(
        ProductFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var normalized = filter.Sku is null
            ? filter
            : filter with { Sku = ProductDetails.NormalizeSku(filter.Sku) };

        return products.ListAsync(normalized, page, cancellationToken);
    }

    private static ProductDetails ToDetails(ProductInput input) =>
        ProductDetails.Create(input.Sku, input.Name, input.Description, input.UnitPrice);

    private async Task<Product> GetTrackedAsync(long id, CancellationToken cancellationToken) =>
        await products.GetTrackedByIdAsync(id, cancellationToken) ?? throw NotFoundException.Product(id);
}
