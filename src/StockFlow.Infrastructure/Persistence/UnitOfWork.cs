using StockFlow.Application.Interfaces;

namespace StockFlow.Infrastructure.Persistence;

public sealed class UnitOfWork(StockFlowDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (DatabaseErrorTranslator.Translate(exception) is { } translated)
        {
            throw translated;
        }
    }
}
