namespace StockFlow.Application.Exceptions;

public sealed class ConcurrencyConflictException : AppException
{
    public ConcurrencyConflictException()
        : base(
            ApplicationErrorCodes.ConcurrencyConflict,
            "O registro foi alterado por outra operação. Consulte o estado atual antes de tentar novamente.")
    {
    }
}
