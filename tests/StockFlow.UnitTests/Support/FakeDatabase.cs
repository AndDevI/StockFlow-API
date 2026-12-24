using StockFlow.Application.Interfaces;
using StockFlow.Domain.Entities;

namespace StockFlow.UnitTests.Support;

internal sealed class FakeDatabase : IUnitOfWork
{
    private readonly List<Action> _pending = [];
    private long _lastId = 100;

    public List<Product> Products { get; } = [];

    public List<Customer> Customers { get; } = [];

    public List<Order> Orders { get; } = [];

    public List<StockMovement> Movements { get; } = [];

    public int QueryCount { get; private set; }

    public int SaveCount { get; private set; }

    public Exception? SaveFailure { get; set; }

    public CancellationToken Token { get; } = new CancellationTokenSource().Token;

    public bool HasPendingAdditions => _pending.Count > 0;

    public void Track<T>(List<T> table, T entity)
        where T : class =>
        _pending.Add(() => table.Add(entity.WithId(++_lastId)));

    public Task<T> QueryAsync<T>(T result, CancellationToken cancellationToken)
    {
        Assert.Equal(Token, cancellationToken);
        QueryCount++;

        return Task.FromResult(result);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        Assert.Equal(Token, cancellationToken);
        SaveCount++;

        if (SaveFailure is not null)
        {
            throw SaveFailure;
        }

        _pending.ForEach(add => add());
        _pending.Clear();

        return Task.CompletedTask;
    }

    public void AssertNothingWritten()
    {
        Assert.Equal(0, SaveCount);
        Assert.False(HasPendingAdditions);
    }
}
