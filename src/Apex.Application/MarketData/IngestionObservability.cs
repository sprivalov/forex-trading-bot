namespace Apex.Application.MarketData;

public readonly record struct IngestionSloSnapshot(
    decimal ThroughputRecordsPerSecond,
    decimal RetryRate,
    decimal CorruptionRate,
    decimal AnomalyRatio,
    DateTime GeneratedAtUtc);

public interface IIngestionObservabilitySink
{
    ValueTask RecordAsync(IngestionMetrics metrics, CancellationToken cancellationToken);
    ValueTask<IngestionSloSnapshot> GetSnapshotAsync(CancellationToken cancellationToken);
}

public sealed class NullIngestionObservabilitySink : IIngestionObservabilitySink
{
    public ValueTask RecordAsync(IngestionMetrics metrics, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public ValueTask<IngestionSloSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(new IngestionSloSnapshot(0m, 0m, 0m, 0m, DateTime.UtcNow));
}
