using StockFlow.Domain.Entities;

namespace StockFlow.Application.DTOs;

public sealed record ProductDto(
    long Id,
    string Sku,
    string Name,
    string? Description,
    decimal UnitPrice,
    int StockQuantity,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt)
{
    public static ProductDto FromEntity(Product product) =>
        new(
            Id: product.Id,
            Sku: product.Sku,
            Name: product.Name,
            Description: product.Description,
            UnitPrice: product.UnitPrice,
            StockQuantity: product.StockQuantity,
            IsActive: product.IsActive,
            CreatedAt: product.CreatedAt,
            UpdatedAt: product.UpdatedAt);
}
