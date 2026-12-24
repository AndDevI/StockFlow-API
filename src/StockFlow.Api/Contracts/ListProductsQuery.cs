using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.DTOs;
using StockFlow.Domain.Entities;

namespace StockFlow.Api.Contracts;

public sealed class ListProductsQuery : PaginationQuery
{
    [FromQuery(Name = "name")]
    [StringLength(ProductDetails.NameMaxLength, ErrorMessage = "O nome deve ter no máximo {1} caracteres.")]
    public string? Name { get; init => field = QueryText.Normalize(value); }

    [FromQuery(Name = "sku")]
    [StringLength(ProductDetails.SkuMaxLength, ErrorMessage = "O SKU deve ter no máximo {1} caracteres.")]
    public string? Sku { get; init => field = QueryText.Normalize(value); }

    [FromQuery(Name = "isActive")]
    public bool? IsActive { get; init; }

    public ProductFilter ToFilter() => new(Name, Sku, IsActive);
}
