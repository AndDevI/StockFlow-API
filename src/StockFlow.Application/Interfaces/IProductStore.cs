using StockFlow.Application.DTOs;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Interfaces;

public interface IProductStore
{
    void Add(Product product);

    Task<Product?> GetTrackedByIdAsync(long id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Product>> GetTrackedByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken);

    Task<ProductDto?> GetByIdAsync(long id, CancellationToken cancellationToken);

    Task<PagedResult<ProductDto>> ListAsync(ProductFilter filter, PageRequest page, CancellationToken cancellationToken);
}
