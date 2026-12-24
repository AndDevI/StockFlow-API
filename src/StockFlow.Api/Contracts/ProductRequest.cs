using System.ComponentModel.DataAnnotations;
using StockFlow.Application.DTOs;

namespace StockFlow.Api.Contracts;

public sealed class ProductRequest
{
    [Required(ErrorMessage = "Informe o SKU.")]
    public string Sku { get; init; } = string.Empty;

    [Required(ErrorMessage = "Informe o nome.")]
    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    [Required(ErrorMessage = "Informe o preço unitário.")]
    public decimal? UnitPrice { get; init; }

    public ProductInput ToInput() => new(Sku, Name, Description, UnitPrice.GetValueOrDefault());
}
