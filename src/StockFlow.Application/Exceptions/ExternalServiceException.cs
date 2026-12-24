namespace StockFlow.Application.Exceptions;

public sealed class ExternalServiceException : AppException
{
    public ExternalServiceException(string message, Exception? innerException = null)
        : base(ApplicationErrorCodes.AddressProviderError, message, innerException)
    {
    }
}
