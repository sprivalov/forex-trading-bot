using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO.Compression;
using System.Text;

namespace Apex.Application.Tests.MarketData;

public sealed class DukascopyDataAdapterTests
{
    [Fact]
    public async Task ReadTicksAsync_MapsToDomainTick_WithUtcNormalization()
    {
        var symbol = new Symbol("EURUSD");
        var ts = new DateTime(2026, 3, 20, 9, 0, 0, DateTimeKind.Utc);
        var client = new StubHistoricalClient(
            CreateCompressedPayload([
                $"{new DateTimeOffset(ts).ToUnixTimeMilliseconds()},1.10000,1.10020"
            ]));
        var adapter = new DukascopyDataAdapter(client, new DukascopyPayloadDecoder(), NullLogger<DukascopyDataAdapter>.Instance);
        var window = new MarketDataWindow(
            symbol,
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 20, 23, 59, 59, DateTimeKind.Utc));

        var items = new List<DomainTick>();
        await foreach (var item in adapter.ReadTicksAsync(window, CancellationToken.None))
        {
            items.Add(item);
        }

        Assert.Single(items);
        Assert.Equal(DateTimeKind.Utc, items[0].TimestampUtc.Kind);
        Assert.Equal(1.10000m, items[0].Bid);
    }

    [Fact]
    public async Task ReadDailyBarsAsync_AggregatesCloseFromTicks()
    {
        var symbol = new Symbol("EURUSD");
        var first = new DateTime(2026, 3, 20, 9, 0, 0, DateTimeKind.Utc);
        var second = new DateTime(2026, 3, 20, 10, 0, 0, DateTimeKind.Utc);
        var client = new StubHistoricalClient(
            CreateCompressedPayload([
                $"{new DateTimeOffset(first).ToUnixTimeMilliseconds()},1.10000,1.10020",
                $"{new DateTimeOffset(second).ToUnixTimeMilliseconds()},1.10100,1.10120"
            ]));
        var adapter = new DukascopyDataAdapter(client, new DukascopyPayloadDecoder(), NullLogger<DukascopyDataAdapter>.Instance);
        var window = new MarketDataWindow(
            symbol,
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 20, 23, 59, 59, DateTimeKind.Utc));

        var bars = new List<DomainOhlcv>();
        await foreach (var bar in adapter.ReadDailyBarsAsync(window, CancellationToken.None))
        {
            bars.Add(bar);
        }

        Assert.Single(bars);
        Assert.Equal(1.10100m, bars[0].Close);
        Assert.False(bars[0].IsAdjusted);
    }

    [Fact]
    public async Task ReadTicksAsync_Throws_WhenPayloadIsMalformed()
    {
        var symbol = new Symbol("EURUSD");
        var client = new StubHistoricalClient(CreateCompressedPayload(["invalid,row"]));
        var adapter = new DukascopyDataAdapter(client, new DukascopyPayloadDecoder(), NullLogger<DukascopyDataAdapter>.Instance);

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
        {
            await foreach (var _ in adapter.ReadTicksAsync(
                               new MarketDataWindow(
                                   symbol,
                                   new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
                                   new DateTime(2026, 3, 20, 23, 59, 59, DateTimeKind.Utc)),
                               CancellationToken.None))
            {
            }
        });
    }

    private static byte[] CreateCompressedPayload(IReadOnlyList<string> lines)
    {
        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.SmallestSize, leaveOpen: true))
        using (var writer = new StreamWriter(gzip, Encoding.UTF8))
        {
            foreach (var line in lines)
            {
                writer.WriteLine(line);
            }
        }

        return stream.ToArray();
    }

    private sealed class StubHistoricalClient : IDukascopyHistoricalClient
    {
        private readonly byte[] _payload;

        public StubHistoricalClient(byte[] payload)
        {
            _payload = payload;
        }

        public Task<DukascopyDownloadPayload> DownloadTickPayloadAsync(Symbol symbol, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken)
            => Task.FromResult(new DukascopyDownloadPayload(_payload, null, 1, new Uri("https://example.test/dukascopy")));
    }
}
