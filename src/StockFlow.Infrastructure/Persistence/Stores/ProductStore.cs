using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Persistence.Stores;

public sealed class ProductStore(StockFlowDbContext context) : IProductStore
{
    private static readonly Expression<Func<Product, ProductDto>> Projection = product => new ProductDto(
        product.Id,
        product.Sku,
        product.Name,
        product.Description,
        product.UnitPrice,
        product.StockQuantity,
        product.IsActive,
        product.CreatedAt,
        product.UpdatedAt);

    public void Add(Product product) => context.Products.Add(product);

    public Task<Product?> GetTrackedByIdAsync(long id, CancellationToken cancellationToken) =>
        context.Products.SingleOrDefaultAsync(product => product.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetTrackedByIdsAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken) =>
        await context.Products.Where(product => ids.Contains(product.Id)).ToListAsync(cancellationToken);

    public Task<ProductDto?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        context.Products.Where(product => product.Id == id).Select(Projection).SingleOrDefaultAsync(cancellationToken);

    public Task<PagedResult<ProductDto>> ListAsync(
        ProductFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        IQueryable<Product> query = context.Products;

        if (filter.Name is not null)
        {
            query = query.Where(product => product.Name.Contains(filter.Name));
        }

        if (filter.Sku is not null)
        {
            query = query.Where(product => product.Sku == filter.Sku);
        }

        if (filter.IsActive is not null)
        {
            query = query.Where(product => product.IsActive == filter.IsActive);
        }

        return query
            .OrderBy(product => product.Id)
            .Select(Projection)
            .ToPagedResultAsync(page, cancellationToken);
    }
}
