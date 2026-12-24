using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Exceptions;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.UnitTests.Infrastructure;

public sealed class DatabaseErrorTranslatorTests
{
    private const int DuplicateKeyInUniqueIndex = 2601;
    private const int UniqueConstraintViolation = 2627;

    [Theory]
    [InlineData(DuplicateKeyInUniqueIndex, "UX_Products_Sku", "duplicate_sku")]
    [InlineData(UniqueConstraintViolation, "UX_Products_Sku", "duplicate_sku")]
    [InlineData(DuplicateKeyInUniqueIndex, "UX_Customers_Email", "duplicate_email")]
    [InlineData(UniqueConstraintViolation, "UX_Customers_Email", "duplicate_email")]
    public void TranslateSqlError_DuplicateSkuOrEmail_ReturnsConflict(int errorNumber, string indexName, string code)
    {
        var translated = DatabaseErrorTranslator.TranslateSqlError(errorNumber, DuplicateKeyMessage(indexName));

        Assert.Equal(code, Assert.IsType<ConflictException>(translated).Code);
    }

    [Theory]
    [InlineData(DuplicateKeyInUniqueIndex)]
    [InlineData(UniqueConstraintViolation)]
    public void TranslateSqlError_RepeatedOrderMovement_ReturnsConcurrencyConflict(int errorNumber)
    {
        var translated = DatabaseErrorTranslator.TranslateSqlError(
            errorNumber,
            DuplicateKeyMessage("UX_StockMovements_OrderId_ProductId_Type"));

        Assert.IsType<ConcurrencyConflictException>(translated);
    }

    [Fact]
    public void TranslateSqlError_Deadlock_ReturnsConcurrencyConflict()
    {
        var translated = DatabaseErrorTranslator.TranslateSqlError(
            1205,
            "Transaction (Process ID 51) was deadlocked on lock resources with another process.");

        Assert.IsType<ConcurrencyConflictException>(translated);
    }

    [Theory]
    [InlineData("UX_OrderItems_OrderId_ProductId")]
    [InlineData("PK_Products")]
    [InlineData("UX_Products_Sku_Archive")]
    [InlineData("ux_products_sku")]
    public void TranslateSqlError_UnmappedIndex_ReturnsNull(string indexName)
    {
        Assert.Null(DatabaseErrorTranslator.TranslateSqlError(
            DuplicateKeyInUniqueIndex,
            DuplicateKeyMessage(indexName)));
    }

    [Theory]
    [InlineData(547)]
    [InlineData(515)]
    [InlineData(4060)]
    [InlineData(-2)]
    public void TranslateSqlError_OtherErrorNumber_ReturnsNullEvenWhenTheIndexIsMentioned(int errorNumber)
    {
        Assert.Null(DatabaseErrorTranslator.TranslateSqlError(errorNumber, DuplicateKeyMessage("UX_Products_Sku")));
    }

    [Fact]
    public void TranslateSqlError_DuplicateEmail_DoesNotExposeTheValue()
    {
        var translated = DatabaseErrorTranslator.TranslateSqlError(
            DuplicateKeyInUniqueIndex,
            DuplicateKeyMessage("UX_Customers_Email", "pessoa.ficticia@example.com"));

        Assert.NotNull(translated);
        Assert.Null(translated.InnerException);
        Assert.DoesNotContain("pessoa.ficticia", translated.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Translate_RowVersionConflict_ReturnsConcurrencyConflict()
    {
        Assert.IsType<ConcurrencyConflictException>(
            DatabaseErrorTranslator.Translate(new DbUpdateConcurrencyException("Conflito.")));
    }

    [Fact]
    public void Translate_KnownFailureDeepInTheChain_IsFound()
    {
        var exception = new InvalidOperationException(
            "Externa.",
            new InvalidOperationException("Intermediária.", new DbUpdateConcurrencyException("Conflito.")));

        Assert.IsType<ConcurrencyConflictException>(DatabaseErrorTranslator.Translate(exception));
    }

    [Fact]
    public void Translate_UnknownFailure_ReturnsNull()
    {
        var exception = new DbUpdateException("Falha.", new InvalidOperationException("Outra causa."));

        Assert.Null(DatabaseErrorTranslator.Translate(exception));
    }

    private static string DuplicateKeyMessage(string indexName, string value = "VALOR") =>
        $"Cannot insert duplicate key row in object 'dbo.Tabela' with unique index '{indexName}'. "
        + $"The duplicate key value is ({value}).";
}
