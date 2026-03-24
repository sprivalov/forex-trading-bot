using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests.MarketData;

public sealed partial class FixtureTiingoDataAdapterTests
{
    [Theory]
    [InlineData("..")]
    [InlineData("../EURUSD")]
    [InlineData("EURUSD/..")]
    [InlineData("/")]
    [InlineData("EURUSD/path")]
    [InlineData("EURUSD\\path")]
    [InlineData("")]
    public async Task FixtureTiingo_RejectsInvalidSymbolForPathTraversal(string invalidSymbol)
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureTiingoDataAdapter(emptyDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
            var window = new MarketDataWindow(
                new Symbol(invalidSymbol),
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));

            var ex = await Assert.ThrowsAsync<ArgumentException>(async () =>
            {
                await foreach (var _ in sut.ReadDailyBarsAsync(window, CancellationToken.None))
                {
                }
            });

            Assert.Equal("window", ex.ParamName);
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_ThrowsWhenFixtureDirectoryNullOrEmpty(string? fixtureDir)
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new FixtureTiingoDataAdapter(fixtureDir!, NullLogger<FixtureTiingoDataAdapter>.Instance));

        Assert.Equal("fixtureDirectory", ex.ParamName);
    }

    [Fact]
    public async Task FixtureTiingo_SkipsInvalidDateRows()
    {
        var fixtureDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        var symbolDir = Path.Combine(fixtureDir, "EURUSD");
        Directory.CreateDirectory(symbolDir);
        var json = """
            [
              {"date":"2026-01-15","open":1.105,"high":1.110,"low":1.102,"close":1.107,"volume":50000},
              {"date":"invalid-date","open":1.106,"high":1.111,"low":1.103,"close":1.108,"volume":50000},
              {"date":"2026-01-17","open":1.107,"high":1.112,"low":1.104,"close":1.109,"volume":50000}
            ]
            """;
        File.WriteAllText(Path.Combine(symbolDir, "tiingo-daily.json"), json);
        try
        {
            var sut = new FixtureTiingoDataAdapter(fixtureDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
            var window = new MarketDataWindow(
                new Symbol("EURUSD"),
                new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 1, 18, 0, 0, 0, DateTimeKind.Utc));

            var bars = new List<DomainOhlcv>();
            await foreach (var bar in sut.ReadDailyBarsAsync(window, CancellationToken.None))
            {
                bars.Add(bar);
            }

            Assert.Equal(2, bars.Count);
            Assert.Equal(new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc), bars[0].TimestampUtc);
            Assert.Equal(new DateTime(2026, 1, 17, 0, 0, 0, DateTimeKind.Utc), bars[1].TimestampUtc);
        }
        finally
        {
            Directory.Delete(fixtureDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureTiingo_FallsBackToSyntheticWhenJsonMalformed()
    {
        var fixtureDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        var symbolDir = Path.Combine(fixtureDir, "EURUSD");
        Directory.CreateDirectory(symbolDir);
        File.WriteAllText(Path.Combine(symbolDir, "tiingo-daily.json"), "not valid json {");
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

            Assert.Equal(2, bars.Count);
            Assert.Equal(1.09500m, bars[0].Open);
            Assert.Equal(1.09600m, bars[1].Open);
        }
        finally
        {
            Directory.Delete(fixtureDir, recursive: true);
        }
    }
}
