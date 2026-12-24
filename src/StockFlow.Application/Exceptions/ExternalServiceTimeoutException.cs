namespace StockFlow.Application.Exceptions;

public sealed class ExternalServiceTimeoutException : AppException
{
    public ExternalServiceTimeoutException(string message, Exception? innerException = null)
        : base(ApplicationErrorCodes.AddressProviderTimeout, message, innerException)
    {
    }
}
