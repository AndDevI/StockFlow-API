using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.IntegrationTests.Support;

internal static class TestDatabase
{
    public const string ConnectionStringVariable = "ConnectionStrings__TestConnection";

    private const string RequiredSuffix = "_Tests";

    public static string ReadConnectionString() =>
        Validate(Environment.GetEnvironmentVariable(ConnectionStringVariable));

    public static string Validate(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Defina {ConnectionStringVariable} com a connection string do SQL Server de teste. "
                + $"O nome do banco deve terminar em {RequiredSuffix}.");
        }

        EnsureTestName(DatabaseNameOf(connectionString));

        return connectionString;
    }

    public static async Task RecreateAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<StockFlowDbContext>();

        EnsureTestName(context.Database.GetDbConnection().Database);
        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();
    }

    private static string DatabaseNameOf(string connectionString)
    {
        try
        {
            return new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            throw new InvalidOperationException($"{ConnectionStringVariable} não é uma connection string válida.");
        }
    }

    private static void EnsureTestName(string databaseName)
    {
        if (!databaseName.EndsWith(RequiredSuffix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Os testes apagam o banco em que rodam e recusam '{databaseName}': "
                + $"o nome deve terminar em {RequiredSuffix}.");
        }
    }
}
