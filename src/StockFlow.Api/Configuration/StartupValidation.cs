using StockFlow.Infrastructure;

namespace StockFlow.Api.Configuration;

public static class StartupValidation
{
    public static void EnsureDatabaseConfigured(this WebApplication app)
    {
        const string name = InfrastructureServiceCollectionExtensions.ConnectionStringName;

        if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString(name)))
        {
            throw new InvalidOperationException(
                $"Defina a connection string em ConnectionStrings__{name} antes de iniciar a API.");
        }
    }
}
