using System.ComponentModel.DataAnnotations;
using StockFlow.Application.DTOs;
using StockFlow.Domain.Enums;

namespace StockFlow.Api.Contracts;

public sealed class CreateStockMovementRequest
{
    [Required(ErrorMessage = "Informe o produto.")]
    [PositiveId]
    public long? ProductId { get; init; }

    [Required(ErrorMessage = "Informe o tipo da movimentação.")]
    public StockMovementType? Type { get; init; }

    [Required(ErrorMessage = "Informe a quantidade.")]
    public int? Quantity { get; init; }

    [Required(ErrorMessage = "Informe o motivo.")]
    public string Reason { get; init; } = string.Empty;

    public CreateStockMovementInput ToInput() =>
        new(ProductId.GetValueOrDefault(), Type.GetValueOrDefault(), Quantity.GetValueOrDefault(), Reason);
}
