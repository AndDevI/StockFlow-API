using System.ComponentModel.DataAnnotations;

namespace StockFlow.Api.Contracts;

public sealed class PositiveIdAttribute : RangeAttribute
{
    public PositiveIdAttribute()
        : base(typeof(long), "1", "9223372036854775807")
    {
        ErrorMessage = "O identificador deve ser um inteiro maior que zero.";
    }
}
