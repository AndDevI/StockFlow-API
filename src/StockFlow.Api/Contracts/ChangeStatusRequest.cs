using System.ComponentModel.DataAnnotations;

namespace StockFlow.Api.Contracts;

public sealed class ChangeStatusRequest
{
    [Required(ErrorMessage = "Informe se o registro está ativo.")]
    public bool? IsActive { get; init; }
}
