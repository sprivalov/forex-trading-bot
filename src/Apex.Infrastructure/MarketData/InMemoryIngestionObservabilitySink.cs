using Apex.Application.MarketData;

namespace Apex.Infrastructure.MarketData;

public sealed class InMemoryIngestionObservabilitySink : IIngestionObservabilitySink
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _totalRecords;
    private decimal _throughput;

    public async ValueTask RecordAsync(IngestionMetrics metrics, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _totalRecords += metrics.TickRecords + metrics.DailyRecords;
            _throughput = metrics.RecordsPerSecond;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask<IngestionSloSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return new IngestionSloSnapshot(
                ThroughputRecordsPerSecond: _throughput,
                RetryRate: 0m,
                CorruptionRate: 0m,
                AnomalyRatio: 0m,
                GeneratedAtUtc: DateTime.UtcNow);
        }
        finally
        {
            _gate.Release();
        }
    }
}
