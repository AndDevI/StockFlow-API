namespace StockFlow.IntegrationTests.Support;

internal sealed class Rendezvous(int participants)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    private readonly TaskCompletionSource _complete = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _arrivals;

    public Task ArriveAsync()
    {
        if (Interlocked.Increment(ref _arrivals) == participants)
        {
            _complete.SetResult();
        }

        return _complete.Task.WaitAsync(Deadline);
    }

    public void AssertEveryoneArrived() => Assert.Equal(participants, _arrivals);
}
