using StockFlow.Domain.Exceptions;

namespace StockFlow.UnitTests.Support;

internal static class Rejection
{
    public static DomainValidationException Validation(string field, Action action)
    {
        var exception = Assert.Throws<DomainValidationException>(action);

        Assert.Equal(DomainErrorCodes.ValidationError, exception.Code);
        Assert.Equal(field, exception.Field);
        Assert.NotEmpty(exception.Message);

        return exception;
    }

    public static BusinessRuleException BusinessRule(string code, Action action)
    {
        var exception = Assert.Throws<BusinessRuleException>(action);

        Assert.Equal(code, exception.Code);
        Assert.NotEmpty(exception.Message);

        return exception;
    }
}
