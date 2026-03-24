using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests.MarketData;

public sealed partial class FixtureTiingoDataAdapterTests
{
    [Fact]
    public async Task FixtureTiingo_ReturnsSyntheticBars()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureTiingoDataAdapter(emptyDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
            var symbol = new Symbol("EURUSD");
            var window = new MarketDataWindow(
                symbol,
                new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 3, 22, 0, 0, 0, DateTimeKind.Utc));

            var bars = new List<DomainOhlcv>();
            await foreach (var bar in sut.ReadDailyBarsAsync(window, CancellationToken.None))
            {
                bars.Add(bar);
            }

            Assert.Equal(3, bars.Count);
            Assert.Equal(1.09500m, bars[0].Open);
            Assert.Equal(1.10000m, bars[0].High);
            Assert.Equal(1.09200m, bars[0].Low);
            Assert.Equal(1.09700m, bars[0].Close);
            Assert.Equal(50000m, bars[0].Volume);
            Assert.Equal(1.09600m, bars[1].Open);
            Assert.Equal(1.10100m, bars[1].High);
            Assert.Equal(1.09300m, bars[1].Low);
            Assert.Equal(1.09800m, bars[1].Close);
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureTiingo_ReadsFixtureJsonWhenPresent()
    {
        var fixtureDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        var symbolDir = Path.Combine(fixtureDir, "EURUSD");
        Directory.CreateDirectory(symbolDir);
        var json = """[{"date":"2026-01-15","open":1.105,"high":1.110,"low":1.102,"close":1.107,"volume":50000}]""";
        File.WriteAllText(Path.Combine(symbolDir, "tiingo-daily.json"), json);
        try
        {
            var sut = new FixtureTiingoDataAdapter(fixtureDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
            var window = new MarketDataWindow(
                new Symbol("EURUSD"),
                new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 1, 16, 0, 0, 0, DateTimeKind.Utc));

            var bars = new List<DomainOhlcv>();
            await foreach (var bar in sut.ReadDailyBarsAsync(window, CancellationToken.None))
            {
                bars.Add(bar);
            }

            Assert.Single(bars);
            Assert.Equal(1.105m, bars[0].Open);
            Assert.Equal(1.110m, bars[0].High);
            Assert.Equal(1.102m, bars[0].Low);
            Assert.Equal(1.107m, bars[0].Close);
            Assert.Equal(50000m, bars[0].Volume);
            Assert.False(bars[0].IsAdjusted);
        }
        finally
        {
            Directory.Delete(fixtureDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureTiingo_AllTimestampsUtc()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureTiingoDataAdapter(emptyDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
            var window = new MarketDataWindow(
                new Symbol("EURUSD"),
                new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 2, 5, 0, 0, 0, DateTimeKind.Utc));

            var bars = new List<DomainOhlcv>();
            await foreach (var bar in sut.ReadDailyBarsAsync(window, CancellationToken.None))
            {
                bars.Add(bar);
            }

            Assert.All(bars, b => Assert.Equal(DateTimeKind.Utc, b.TimestampUtc.Kind));
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureTiingo_AllPricesDecimal()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureTiingoDataAdapter(emptyDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
            var window = new MarketDataWindow(
                new Symbol("EURUSD"),
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            var bars = new List<DomainOhlcv>();
            await foreach (var bar in sut.ReadDailyBarsAsync(window, CancellationToken.None))
            {
                bars.Add(bar);
            }

            Assert.Single(bars);
            Assert.Equal(1.09500m, bars[0].Open);
            Assert.Equal(1.10000m, bars[0].High);
            Assert.Equal(1.09200m, bars[0].Low);
            Assert.Equal(1.09700m, bars[0].Close);
            Assert.Equal(50000m, bars[0].Volume);
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureTiingo_ReadTicksThrowsNotSupported()
    {
        var sut = new FixtureTiingoDataAdapter(Path.GetTempPath(), NullLogger<FixtureTiingoDataAdapter>.Instance);
        var window = new MarketDataWindow(
            new Symbol("EURUSD"),
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));

        var ex = await Assert.ThrowsAsync<NotSupportedException>(async () =>
        {
            await foreach (var _ in sut.ReadTicksAsync(window, CancellationToken.None))
            {
            }
        });

        Assert.Contains("daily", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FixtureTiingo_WindowFiltersCorrectly()
    {
        var fixtureDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        var symbolDir = Path.Combine(fixtureDir, "EURUSD");
        Directory.CreateDirectory(symbolDir);
        var json = """
            [
              {"date":"2026-01-01","open":1.095,"high":1.100,"low":1.092,"close":1.097,"volume":50000},
              {"date":"2026-01-15","open":1.105,"high":1.110,"low":1.102,"close":1.107,"volume":50000},
              {"date":"2026-01-16","open":1.106,"high":1.111,"low":1.103,"close":1.108,"volume":50000},
              {"date":"2026-01-17","open":1.107,"high":1.112,"low":1.104,"close":1.109,"volume":50000},
              {"date":"2026-01-20","open":1.108,"high":1.113,"low":1.105,"close":1.110,"volume":50000},
              {"date":"2026-01-31","open":1.117,"high":1.122,"low":1.114,"close":1.119,"volume":50000}
            ]
            """;
        File.WriteAllText(Path.Combine(symbolDir, "tiingo-daily.json"), json);
        try
        {
            var sut = new FixtureTiingoDataAdapter(fixtureDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
            var window = new MarketDataWindow(
                new Symbol("EURUSD"),
                new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 1, 20, 0, 0, 0, DateTimeKind.Utc));

            var bars = new List<DomainOhlcv>();
            await foreach (var bar in sut.ReadDailyBarsAsync(window, CancellationToken.None))
            {
                bars.Add(bar);
            }

            Assert.Equal(4, bars.Count);
            Assert.Equal(new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc), bars[0].TimestampUtc);
            Assert.Equal(new DateTime(2026, 1, 16, 0, 0, 0, DateTimeKind.Utc), bars[1].TimestampUtc);
            Assert.Equal(new DateTime(2026, 1, 17, 0, 0, 0, DateTimeKind.Utc), bars[2].TimestampUtc);
            Assert.Equal(new DateTime(2026, 1, 20, 0, 0, 0, DateTimeKind.Utc), bars[3].TimestampUtc);
        }
        finally
        {
            Directory.Delete(fixtureDir, recursive: true);
        }
    }

}
