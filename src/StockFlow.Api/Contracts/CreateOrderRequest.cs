using System.ComponentModel.DataAnnotations;
using StockFlow.Application.DTOs;

namespace StockFlow.Api.Contracts;

public sealed class CreateOrderRequest : IValidatableObject
{
    [Required(ErrorMessage = "Informe o cliente.")]
    [PositiveId]
    public long? CustomerId { get; init; }

    [Required(ErrorMessage = "Informe os itens do pedido.")]
    public IReadOnlyList<CreateOrderItemRequest?>? Items { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Items is not null && Items.Contains(null))
        {
            yield return new ValidationResult("Os itens do pedido não podem ser nulos.", [nameof(Items)]);
        }
    }

    public CreateOrderInput ToInput() =>
        new(
            CustomerId.GetValueOrDefault(),
            (Items ?? []).OfType<CreateOrderItemRequest>().Select(item => item.ToInput()).ToList());
}
