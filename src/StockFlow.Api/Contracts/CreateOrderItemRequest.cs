using System.ComponentModel.DataAnnotations;
using StockFlow.Application.DTOs;

namespace StockFlow.Api.Contracts;

public sealed class CreateOrderItemRequest
{
    [Required(ErrorMessage = "Informe o produto.")]
    [PositiveId]
    public long? ProductId { get; init; }

    [Required(ErrorMessage = "Informe a quantidade.")]
    public int? Quantity { get; init; }

    public CreateOrderItemInput ToInput() => new(ProductId.GetValueOrDefault(), Quantity.GetValueOrDefault());
}
