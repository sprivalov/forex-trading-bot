using Apex.Application.MarketData;
using Apex.Infrastructure.MarketData;

namespace Apex.Application.Tests.MarketData;

public sealed class IngestionObservabilityTests
{
    [Fact]
    public async Task InMemorySink_StoresLatestThroughput()
    {
        var sink = new InMemoryIngestionObservabilitySink();
        var now = DateTime.UtcNow;
        await sink.RecordAsync(new IngestionMetrics(100, 10, now, now.AddSeconds(1), 110m), CancellationToken.None);
        await sink.RecordAsync(new IngestionMetrics(200, 20, now, now.AddSeconds(1), 220m), CancellationToken.None);

        var snapshot = await sink.GetSnapshotAsync(CancellationToken.None);

        Assert.Equal(220m, snapshot.ThroughputRecordsPerSecond);
        Assert.Equal(0m, snapshot.RetryRate);
        Assert.Equal(0m, snapshot.CorruptionRate);
        Assert.Equal(0m, snapshot.AnomalyRatio);
    }
}
