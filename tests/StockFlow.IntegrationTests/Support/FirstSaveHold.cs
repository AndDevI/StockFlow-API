namespace StockFlow.IntegrationTests.Support;

internal sealed class FirstSaveHold
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    private readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _arrivals;

    public Task HoldAsync()
    {
        if (Interlocked.Increment(ref _arrivals) > 1)
        {
            return Task.CompletedTask;
        }

        _arrived.SetResult();

        return _released.Task.WaitAsync(Deadline);
    }

    public Task WaitForArrivalAsync() => _arrived.Task.WaitAsync(Deadline);

    public void Release() => _released.SetResult();
}
