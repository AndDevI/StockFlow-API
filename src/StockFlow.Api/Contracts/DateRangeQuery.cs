using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace StockFlow.Api.Contracts;

public abstract class DateRangeQuery : PaginationQuery, IValidatableObject
{
    [FromQuery(Name = "from")]
    public DateTime? From { get; init; }

    [FromQuery(Name = "to")]
    public DateTime? To { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From > To)
        {
            yield return new ValidationResult("A data inicial não pode ser maior que a data final.", [nameof(From)]);
        }
    }
}
