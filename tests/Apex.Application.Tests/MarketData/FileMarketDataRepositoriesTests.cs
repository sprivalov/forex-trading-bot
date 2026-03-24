using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;

namespace Apex.Application.Tests.MarketData;

public sealed class FileMarketDataRepositoriesTests
{
    [Fact]
    public async Task FileTimeSeriesRepository_PersistsAcrossInstances_AndRemainsIdempotent()
    {
        var dir = CreateTempDirectory();
        try
        {
            var symbol = new Symbol("EURUSD");
            var ts = new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc);
            var first = new FileTimeSeriesRepository(dir);
            await first.UpsertTicksAsync(symbol, MarketDataSource.Primary, [new DomainTick(symbol, 1.1m, 1.1002m, ts)], CancellationToken.None);
            await first.UpsertTicksAsync(symbol, MarketDataSource.Primary, [new DomainTick(symbol, 1.2m, 1.2002m, ts)], CancellationToken.None);

            var second = new FileTimeSeriesRepository(dir);
            var stored = await second.ReadTicksAsync(symbol, MarketDataSource.Primary, ts.AddMinutes(-1), ts.AddMinutes(1), CancellationToken.None);

            Assert.Single(stored);
            Assert.Equal(1.2m, stored[0].Bid);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task FileIngestionCheckpointRepository_PersistsWatermarkAcrossInstances()
    {
        var dir = CreateTempDirectory();
        try
        {
            var symbol = new Symbol("EURUSD");
            var watermark = new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc);
            var first = new FileIngestionCheckpointRepository(dir);
            await first.SaveWatermarkUtcAsync(symbol, MarketDataSource.Primary, MarketDataTimeframe.Tick, watermark, CancellationToken.None);

            var second = new FileIngestionCheckpointRepository(dir);
            var stored = await second.GetWatermarkUtcAsync(symbol, MarketDataSource.Primary, MarketDataTimeframe.Tick, CancellationToken.None);

            Assert.Equal(watermark, stored);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task FileIngestionCheckpointRepository_ListWatermarksAsync_ReturnsRows()
    {
        var dir = CreateTempDirectory();
        try
        {
            var repository = new FileIngestionCheckpointRepository(dir);
            var eurusd = new Symbol("EURUSD");
            var aapl = new Symbol("AAPL");
            await repository.SaveWatermarkUtcAsync(
                eurusd,
                MarketDataSource.Primary,
                MarketDataTimeframe.Tick,
                new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc),
                CancellationToken.None);
            await repository.SaveWatermarkUtcAsync(
                aapl,
                MarketDataSource.Secondary,
                MarketDataTimeframe.Daily,
                new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
                CancellationToken.None);

            var rows = await repository.ListWatermarksAsync(CancellationToken.None);

            Assert.Equal(2, rows.Count);
            Assert.Contains(rows, x => x.Symbol.Value == "EURUSD" && x.Source == MarketDataSource.Primary);
            Assert.Contains(rows, x => x.Symbol.Value == "AAPL" && x.Source == MarketDataSource.Secondary);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task FileIngestionCheckpointRepository_AllowsConcurrentWritersAcrossInstances()
    {
        var dir = CreateTempDirectory();
        try
        {
            var symbol = new Symbol("EURUSD");
            var writes = Enumerable.Range(0, 16)
                .Select(async i =>
                {
                    var repo = new FileIngestionCheckpointRepository(dir);
                    var watermark = new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc).AddSeconds(i);
                    await repo.SaveWatermarkUtcAsync(
                        symbol,
                        MarketDataSource.Primary,
                        MarketDataTimeframe.Tick,
                        watermark,
                        CancellationToken.None);
                });

            await Task.WhenAll(writes);

            var reader = new FileIngestionCheckpointRepository(dir);
            var stored = await reader.GetWatermarkUtcAsync(
                symbol,
                MarketDataSource.Primary,
                MarketDataTimeframe.Tick,
                CancellationToken.None);
            Assert.NotNull(stored);
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task FileTimeSeriesRepository_ReadLatestDailyBarsAsync_ReturnsNewestRows()
    {
        var dir = CreateTempDirectory();
        try
        {
            var repository = new FileTimeSeriesRepository(dir);
            var symbol = new Symbol("EURUSD");
            var t1 = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
            var t2 = t1.AddDays(1);
            var t3 = t1.AddDays(2);

            await repository.UpsertDailyBarsAsync(symbol, MarketDataSource.Primary, [
                new DomainOhlcv(symbol, 1m, 2m, 1m, 1.5m, 100m, t1, false),
                new DomainOhlcv(symbol, 2m, 3m, 2m, 2.5m, 110m, t2, false),
                new DomainOhlcv(symbol, 3m, 4m, 3m, 3.5m, 120m, t3, false)
            ], CancellationToken.None);

            var rows = await repository.ReadLatestDailyBarsAsync(symbol, 2, CancellationToken.None);

            Assert.Equal(2, rows.Count);
            Assert.Equal(t3, rows[0].TimestampUtc);
            Assert.Equal(t2, rows[1].TimestampUtc);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"apex-marketdata-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
