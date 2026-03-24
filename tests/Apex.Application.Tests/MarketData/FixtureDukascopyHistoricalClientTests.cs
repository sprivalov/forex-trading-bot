using System.IO.Compression;
using System.Text;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests.MarketData;

public sealed class FixtureDukascopyHistoricalClientTests
{
    [Fact]
    public async Task FixtureDukascopy_ReturnsSyntheticWhenNoFile()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureDukascopyHistoricalClient(emptyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
            var symbol = new Symbol("EURUSD");
            var start = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
            var end = new DateTime(2026, 3, 20, 23, 59, 59, DateTimeKind.Utc);

            var payload = await sut.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None);

            var decoder = new DukascopyPayloadDecoder();
            var ticks = decoder.DecodeTicks(symbol, payload.Content, CancellationToken.None);

            Assert.Equal(100, ticks.Count);
            Assert.Equal(1.09990m, ticks[0].Bid);
            Assert.Equal(1.10000m, ticks[0].Ask);
            Assert.Equal(1.10089m, ticks[99].Bid);
            Assert.Equal(1.10099m, ticks[99].Ask);
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureDukascopy_ReadsFixtureFileWhenPresent()
    {
        var fixtureDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        var symbolDir = Path.Combine(fixtureDir, "EURUSD");
        Directory.CreateDirectory(symbolDir);
        var fixturePath = Path.Combine(symbolDir, "20260101-20260102.csv");
        var rawCsv = "1767225600000,1.09900,1.09910\n1767225601000,1.09901,1.09911\n";
        File.WriteAllText(fixturePath, rawCsv);
        try
        {
            var sut = new FixtureDukascopyHistoricalClient(fixtureDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
            var symbol = new Symbol("EURUSD");
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = new DateTime(2026, 1, 2, 23, 59, 59, DateTimeKind.Utc);

            var payload = await sut.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None);

            var decompressed = DecompressGzip(payload.Content);
            var contentStr = Encoding.UTF8.GetString(decompressed);
            Assert.Contains("1767225600000", contentStr);
            Assert.Contains("1.09900", contentStr);

            var decoder = new DukascopyPayloadDecoder();
            var ticks = decoder.DecodeTicks(symbol, payload.Content, CancellationToken.None);
            Assert.Equal(2, ticks.Count);
            Assert.Equal(1.09900m, ticks[0].Bid);
            Assert.Equal(1.09910m, ticks[0].Ask);
        }
        finally
        {
            Directory.Delete(fixtureDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureDukascopy_SyntheticPayloadDecodable()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureDukascopyHistoricalClient(emptyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
            var symbol = new Symbol("EURUSD");
            var start = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);
            var end = start.AddDays(1);

            var payload = await sut.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None);

            var decoder = new DukascopyPayloadDecoder();
            var ticks = decoder.DecodeTicks(symbol, payload.Content, CancellationToken.None);

            Assert.NotEmpty(ticks);
            Assert.All(ticks, t => Assert.Equal("EURUSD", t.Symbol.Value));
            Assert.All(ticks, t => Assert.True(t.Bid > 0 && t.Ask > 0));
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureDukascopy_TimestampsAreStrictUtc()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureDukascopyHistoricalClient(emptyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
            var symbol = new Symbol("EURUSD");
            var start = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = start.AddHours(1);

            var payload = await sut.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None);

            var decoder = new DukascopyPayloadDecoder();
            var ticks = decoder.DecodeTicks(symbol, payload.Content, CancellationToken.None);

            Assert.All(ticks, t => Assert.Equal(DateTimeKind.Utc, t.TimestampUtc.Kind));
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../EURUSD")]
    [InlineData("EURUSD/..")]
    [InlineData("/")]
    [InlineData("EURUSD/path")]
    [InlineData("EURUSD\\path")]
    [InlineData("")]
    public async Task FixtureDukascopy_RejectsInvalidSymbolForPathTraversal(string invalidSymbol)
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureDukascopyHistoricalClient(emptyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
            var symbol = new Symbol(invalidSymbol);
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = start.AddDays(1);

            var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
                sut.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None));

            Assert.Equal("symbol", ex.ParamName);
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    [Fact]
    public async Task FixtureDukascopy_PricesAreDecimal()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            var sut = new FixtureDukascopyHistoricalClient(emptyDir, NullLogger<FixtureDukascopyHistoricalClient>.Instance);
            var symbol = new Symbol("EURUSD");
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = start.AddDays(1);

            var payload = await sut.DownloadTickPayloadAsync(symbol, start, end, CancellationToken.None);

            var decoder = new DukascopyPayloadDecoder();
            var ticks = decoder.DecodeTicks(symbol, payload.Content, CancellationToken.None);

            Assert.Equal(1.09990m, ticks[0].Bid);
            Assert.Equal(1.10000m, ticks[0].Ask);
            Assert.Equal(ticks[0].Bid + 0.00010m, ticks[0].Ask);
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }
    }

    private static byte[] DecompressGzip(byte[] compressed)
    {
        using var input = new MemoryStream(compressed, writable: false);
        using var gzip = new GZipStream(input, CompressionMode.Decompress, leaveOpen: false);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }
}
