using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;

namespace Apex.Application.Tests.MarketData;

public sealed class InMemoryTimeSeriesRepositoryTests
{
    [Fact]
    public async Task UpsertTicksAsync_KeepsDistinctRecordsPerSourceAtSameTimestamp()
    {
        var repository = new InMemoryTimeSeriesRepository();
        var symbol = new Symbol("EURUSD");
        var ts = new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc);

        await repository.UpsertTicksAsync(symbol, MarketDataSource.Primary, [
            new DomainTick(symbol, 1.1000m, 1.1002m, ts)
        ], CancellationToken.None);
        await repository.UpsertTicksAsync(symbol, MarketDataSource.Secondary, [
            new DomainTick(symbol, 1.2000m, 1.2002m, ts)
        ], CancellationToken.None);

        var primary = await repository.ReadTicksAsync(symbol, MarketDataSource.Primary, ts.AddMinutes(-1), ts.AddMinutes(1), CancellationToken.None);
        var secondary = await repository.ReadTicksAsync(symbol, MarketDataSource.Secondary, ts.AddMinutes(-1), ts.AddMinutes(1), CancellationToken.None);
        Assert.Single(primary);
        Assert.Single(secondary);
    }

    [Fact]
    public async Task ReadLatestDailyBarsAsync_ReturnsNewestRowsForSymbol()
    {
        var repository = new InMemoryTimeSeriesRepository();
        var symbol = new Symbol("EURUSD");
        var t1 = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        var t2 = t1.AddDays(1);
        var t3 = t1.AddDays(2);

        await repository.UpsertDailyBarsAsync(symbol, MarketDataSource.Primary, [
            new DomainOhlcv(symbol, 1m, 2m, 1m, 1.5m, 10m, t1, false),
            new DomainOhlcv(symbol, 2m, 3m, 2m, 2.5m, 20m, t2, false),
            new DomainOhlcv(symbol, 3m, 4m, 3m, 3.5m, 30m, t3, false)
        ], CancellationToken.None);

        var latest = await repository.ReadLatestDailyBarsAsync(symbol, 2, CancellationToken.None);

        Assert.Equal(2, latest.Count);
        Assert.Equal(t3, latest[0].TimestampUtc);
        Assert.Equal(t2, latest[1].TimestampUtc);
    }
}
