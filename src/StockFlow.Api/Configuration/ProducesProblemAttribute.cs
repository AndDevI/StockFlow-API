using Microsoft.AspNetCore.Mvc;

namespace StockFlow.Api.Configuration;

public sealed class ProducesProblemAttribute : ProducesResponseTypeAttribute
{
    public ProducesProblemAttribute(int statusCode)
        : base(
            statusCode == StatusCodes.Status400BadRequest ? typeof(ValidationProblemDetails) : typeof(ProblemDetails),
            statusCode,
            ProblemResponse.ContentType)
    {
        Description = ProblemDefaults.TitleFor(statusCode);
    }
}
