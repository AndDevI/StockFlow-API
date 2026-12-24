using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Exceptions;

namespace StockFlow.Infrastructure.Persistence;

public static class DatabaseErrorTranslator
{
    private const int DeadlockVictim = 1205;
    private const int DuplicateKeyInUniqueIndex = 2601;
    private const int UniqueConstraintViolation = 2627;

    public static AppException? Translate(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var translated = current switch
            {
                DbUpdateConcurrencyException => new ConcurrencyConflictException(),
                SqlException sqlException => TranslateSqlErrors(sqlException.Errors),
                _ => null
            };

            if (translated is not null)
            {
                return translated;
            }
        }

        return null;
    }

    public static AppException? TranslateSqlError(int errorNumber, string message) =>
        errorNumber switch
        {
            DeadlockVictim => new ConcurrencyConflictException(),
            DuplicateKeyInUniqueIndex or UniqueConstraintViolation => TranslateUniqueViolation(message),
            _ => null
        };

    private static AppException? TranslateSqlErrors(SqlErrorCollection errors) =>
        errors
            .Cast<SqlError>()
            .Select(error => TranslateSqlError(error.Number, error.Message))
            .FirstOrDefault(translated => translated is not null);

    private static AppException? TranslateUniqueViolation(string message)
    {
        if (Mentions(message, DatabaseNames.UniqueProductSku))
        {
            return new ConflictException(ApplicationErrorCodes.DuplicateSku, "Já existe um produto com este SKU.");
        }

        if (Mentions(message, DatabaseNames.UniqueCustomerEmail))
        {
            return new ConflictException(ApplicationErrorCodes.DuplicateEmail, "Já existe um cliente com este e-mail.");
        }

        return Mentions(message, DatabaseNames.UniqueOrderMovement) ? new ConcurrencyConflictException() : null;
    }

    private static bool Mentions(string message, string indexName) =>
        message.Contains($"'{indexName}'", StringComparison.Ordinal);
}
