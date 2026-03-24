using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.MarketData;

public sealed class MarketDataValidatorTests
{
    [Fact]
    public async Task ValidateDailyCloseAsync_EmitsAnomaly_WhenThresholdExceeded()
    {
        var validator = new MarketDataValidator();
        var dukascopy = AsAsync([
            new DomainOhlcv(
                new Symbol("AAPL"), 100m, 101m, 99m, 100m, 1000m,
                new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc), false)
        ]);
        var tiingo = AsAsync([
            new DomainOhlcv(
                new Symbol("AAPL"), 100m, 101m, 99m, 103m, 1000m,
                new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc), true)
        ]);

        var anomalies = new List<DataAnomalyEvent>();
        await foreach (var anomaly in validator.ValidateDailyCloseAsync(dukascopy, tiingo, 1.5m, "corr-123", CancellationToken.None))
        {
            anomalies.Add(anomaly);
        }

        Assert.Single(anomalies);
        Assert.Equal(3m, anomalies[0].Delta);
        Assert.Equal("corr-123", anomalies[0].CorrelationId);
    }

    private static async IAsyncEnumerable<DomainOhlcv> AsAsync(IEnumerable<DomainOhlcv> bars)
    {
        foreach (var bar in bars)
        {
            yield return bar;
            await Task.Yield();
        }
    }
}
