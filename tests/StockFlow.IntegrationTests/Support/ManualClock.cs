namespace StockFlow.IntegrationTests.Support;

internal sealed class ManualClock : TimeProvider
{
    public static readonly DateTime Start = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    public DateTime Now { get; set; } = Start;

    public override DateTimeOffset GetUtcNow() => new(Now);

    public void Reset() => Now = Start;
}
