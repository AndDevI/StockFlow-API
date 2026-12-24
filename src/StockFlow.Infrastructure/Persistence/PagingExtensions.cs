using Microsoft.EntityFrameworkCore;
using StockFlow.Application.DTOs;

namespace StockFlow.Infrastructure.Persistence;

internal static class PagingExtensions
{
    internal static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query.Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);

        return new PagedResult<T>(items, page.Page, page.PageSize, totalItems);
    }
}
