namespace StockFlow.Domain.Exceptions;

public sealed class DomainValidationException : DomainException
{
    public DomainValidationException(string field, string message)
        : this(DomainErrorCodes.ValidationError, field, message)
    {
    }

    public DomainValidationException(string code, string field, string message)
        : base(code, message)
    {
        Field = field;
    }

    public string Field { get; }
}
