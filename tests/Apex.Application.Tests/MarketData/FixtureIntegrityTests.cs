using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests.MarketData;

/// <summary>
/// DS-6: Fixture data integrity tests. Validates committed fixture files
/// at data/fixtures/dukascopy and data/fixtures/tiingo.
/// </summary>
public sealed class FixtureIntegrityTests
{
    private static string GetFixtureRoot()
    {
        var baseDir = AppContext.BaseDirectory;
        var dir = Path.GetDirectoryName(baseDir);
        for (var i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
        {
            var dukascopy = Path.Combine(dir, "data", "fixtures", "dukascopy");
            if (Directory.Exists(dukascopy) && File.Exists(Path.Combine(dukascopy, "EURUSD", "20260101-20260107.csv")))
            {
                return Path.Combine(dir, "data", "fixtures");
            }
            dir = Path.GetDirectoryName(dir);
        }
        return Path.Combine(Directory.GetCurrentDirectory(), "data", "fixtures");
    }

    [Fact]
    public async Task DukascopyFixture_Decodable()
    {
        var root = GetFixtureRoot();
        var dukascopyDir = Path.Combine(root, "dukascopy");
        var csvPath = Path.Combine(dukascopyDir, "EURUSD", "20260101-20260107.csv");
        Assert.True(File.Exists(csvPath), $"Dukascopy fixture not found at {csvPath}; run tools/gen-fixture to generate.");

        var client = new FixtureDukascopyHistoricalClient(dukascopyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 1, 7, 23, 59, 59, DateTimeKind.Utc);

        var payload = await client.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None);
        var decoder = new DukascopyPayloadDecoder();
        var ticks = decoder.DecodeTicks(symbol, payload.Content, CancellationToken.None);

        Assert.True(ticks.Count > 0, "Dukascopy fixture must decode to at least one tick.");
    }

    [Fact]
    public async Task DukascopyFixture_AllUtc()
    {
        var root = GetFixtureRoot();
        var dukascopyDir = Path.Combine(root, "dukascopy");
        var csvPath = Path.Combine(dukascopyDir, "EURUSD", "20260101-20260107.csv");
        Assert.True(File.Exists(csvPath), $"Dukascopy fixture not found at {csvPath}; run tools/gen-fixture to generate.");

        var client = new FixtureDukascopyHistoricalClient(dukascopyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 1, 7, 23, 59, 59, DateTimeKind.Utc);

        var payload = await client.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None);
        var decoder = new DukascopyPayloadDecoder();
        var ticks = decoder.DecodeTicks(symbol, payload.Content, CancellationToken.None);

        foreach (var tick in ticks)
        {
            Assert.Equal(DateTimeKind.Utc, tick.TimestampUtc.Kind);
        }
    }

    [Fact]
    public async Task DukascopyFixture_NoDuplicateTimestamps()
    {
        var root = GetFixtureRoot();
        var dukascopyDir = Path.Combine(root, "dukascopy");
        var csvPath = Path.Combine(dukascopyDir, "EURUSD", "20260101-20260107.csv");
        Assert.True(File.Exists(csvPath), $"Dukascopy fixture not found at {csvPath}; run tools/gen-fixture to generate.");

        var client = new FixtureDukascopyHistoricalClient(dukascopyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 1, 7, 23, 59, 59, DateTimeKind.Utc);

        var payload = await client.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None);
        var decoder = new DukascopyPayloadDecoder();
        var ticks = decoder.DecodeTicks(symbol, payload.Content, CancellationToken.None);

        var distinct = ticks.Select(t => t.TimestampUtc).Distinct().Count();
        Assert.Equal(ticks.Count, distinct);
    }

    [Fact]
    public async Task TiingoFixture_Deserializable()
    {
        var root = GetFixtureRoot();
        var tiingoDir = Path.Combine(root, "tiingo");
        var jsonPath = Path.Combine(tiingoDir, "EURUSD", "tiingo-daily.json");
        Assert.True(File.Exists(jsonPath), $"Tiingo fixture not found at {jsonPath}; run tools/gen-fixture to generate.");

        var adapter = new FixtureTiingoDataAdapter(tiingoDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
        var window = new MarketDataWindow(
            new Symbol("EURUSD"),
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 30, 23, 59, 59, DateTimeKind.Utc));

        var bars = new List<DomainOhlcv>();
        await foreach (var bar in adapter.ReadDailyBarsAsync(window, CancellationToken.None))
        {
            bars.Add(bar);
        }

        Assert.True(bars.Count >= 30, "Tiingo fixture must produce at least 30 daily bars for Jan 1-30.");
    }

    [Fact]
    public async Task TiingoFixture_AllUtc()
    {
        var root = GetFixtureRoot();
        var tiingoDir = Path.Combine(root, "tiingo");
        var jsonPath = Path.Combine(tiingoDir, "EURUSD", "tiingo-daily.json");
        Assert.True(File.Exists(jsonPath), $"Tiingo fixture not found at {jsonPath}; run tools/gen-fixture to generate.");

        var adapter = new FixtureTiingoDataAdapter(tiingoDir, NullLogger<FixtureTiingoDataAdapter>.Instance);
        var window = new MarketDataWindow(
            new Symbol("EURUSD"),
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 30, 23, 59, 59, DateTimeKind.Utc));

        await foreach (var bar in adapter.ReadDailyBarsAsync(window, CancellationToken.None))
        {
            Assert.Equal(DateTimeKind.Utc, bar.TimestampUtc.Kind);
        }
    }

    [Fact]
    public async Task CrossSource_NoAnomaliesInFixtures()
    {
        var root = GetFixtureRoot();
        var dukascopyDir = Path.Combine(root, "dukascopy");
        var tiingoDir = Path.Combine(root, "tiingo");
        var csvPath = Path.Combine(dukascopyDir, "EURUSD", "20260101-20260107.csv");
        var jsonPath = Path.Combine(tiingoDir, "EURUSD", "tiingo-daily.json");
        Assert.True(File.Exists(csvPath) && File.Exists(jsonPath), $"Fixtures not found (Dukascopy: {csvPath}, Tiingo: {jsonPath}); run tools/gen-fixture to generate.");

        var dukascopyClient = new FixtureDukascopyHistoricalClient(dukascopyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
        var decoder = new DukascopyPayloadDecoder();
        var dukascopyAdapter = new DukascopyDataAdapter(
            dukascopyClient,
            decoder,
            NullLogger<DukascopyDataAdapter>.Instance);
        var tiingoAdapter = new FixtureTiingoDataAdapter(tiingoDir, NullLogger<FixtureTiingoDataAdapter>.Instance);

        var window = new MarketDataWindow(
            new Symbol("EURUSD"),
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 7, 23, 59, 59, DateTimeKind.Utc));

        var dukascopyBars = new List<DomainOhlcv>();
        await foreach (var bar in dukascopyAdapter.ReadDailyBarsAsync(window, CancellationToken.None))
        {
            dukascopyBars.Add(bar);
        }

        var tiingoBars = new List<DomainOhlcv>();
        await foreach (var bar in tiingoAdapter.ReadDailyBarsAsync(window, CancellationToken.None))
        {
            tiingoBars.Add(bar);
        }

        var validator = new MarketDataValidator();
        var anomalies = new List<DataAnomalyEvent>();
        await foreach (var anomaly in validator.ValidateDailyCloseAsync(
            ToAsync(dukascopyBars),
            ToAsync(tiingoBars),
            0.01m,
            "fixture-integrity",
            CancellationToken.None))
        {
            anomalies.Add(anomaly);
        }

        Assert.Empty(anomalies);
    }

    private static async IAsyncEnumerable<DomainOhlcv> ToAsync(IEnumerable<DomainOhlcv> bars)
    {
        foreach (var bar in bars)
        {
            yield return bar;
            await Task.Yield();
        }
    }
}
