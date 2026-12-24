using Microsoft.EntityFrameworkCore.Diagnostics;

namespace StockFlow.IntegrationTests.Support;

internal sealed class SaveCheckpoint : SaveChangesInterceptor
{
    private int _count;

    public Func<Task>? BeforeSave { get; set; }

    public int Count => Volatile.Read(ref _count);

    public void Reset()
    {
        BeforeSave = null;
        Volatile.Write(ref _count, 0);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);

        if (BeforeSave is { } beforeSave)
        {
            await beforeSave();
        }

        return result;
    }
}
