using StockFlow.Application.DTOs;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.UnitTests.Support;

internal sealed class FakeProductStore(FakeDatabase database) : IProductStore
{
    public ProductFilter? ReceivedFilter { get; private set; }

    public PagedResult<ProductDto> Page { get; } = new([], 2, 30, 31);

    public void Add(Product product) => database.Track(database.Products, product);

    public Task<Product?> GetTrackedByIdAsync(long id, CancellationToken cancellationToken) =>
        database.QueryAsync(Find(id), cancellationToken);

    public Task<IReadOnlyList<Product>> GetTrackedByIdsAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken) =>
        database.QueryAsync<IReadOnlyList<Product>>(
            database.Products.Where(product => ids.Contains(product.Id)).ToList(),
            cancellationToken);

    public Task<ProductDto?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        database.QueryAsync(Find(id) is { } product ? ProductDto.FromEntity(product) : null, cancellationToken);

    public Task<PagedResult<ProductDto>> ListAsync(
        ProductFilter filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        Assert.Equal(new PageRequest(2, 30), page);
        ReceivedFilter = filter;

        return database.QueryAsync(Page, cancellationToken);
    }

    private Product? Find(long id) => database.Products.SingleOrDefault(product => product.Id == id);
}
