using System.IO.Compression;
using System.Text;
using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests.MarketData;

public sealed class MarketDataAclContractTests
{
    [Fact]
    public async Task DukascopyAcl_MapsCanonicalTickWithUtcAndPositiveSpread()
    {
        var symbol = new Symbol("EURUSD");
        var ts = new DateTime(2026, 1, 26, 10, 30, 0, DateTimeKind.Utc);
        var client = new StubHistoricalClient(CreateCompressedPayload([
            $"{new DateTimeOffset(ts).ToUnixTimeMilliseconds()},1.10000,1.10030"
        ]));
        var adapter = new DukascopyDataAdapter(client, new DukascopyPayloadDecoder(), NullLogger<DukascopyDataAdapter>.Instance);

        var ticks = new List<DomainTick>();
        await foreach (var tick in adapter.ReadTicksAsync(
                           new MarketDataWindow(symbol, ts.AddHours(-1), ts.AddHours(1)),
                           CancellationToken.None))
        {
            ticks.Add(tick);
        }

        Assert.Single(ticks);
        Assert.Equal(symbol, ticks[0].Symbol);
        Assert.Equal(DateTimeKind.Utc, ticks[0].TimestampUtc.Kind);
        Assert.True(ticks[0].Ask >= ticks[0].Bid);
    }

    [Fact]
    public async Task TiingoAcl_MapsCanonicalDailyBarWithUtcAndAdjustmentSignal()
    {
        var json = """
                   [
                     {
                       "date":"2026-01-26T00:00:00-05:00",
                       "open":1.1,
                       "high":1.2,
                       "low":1.0,
                       "close":1.15,
                       "volume":100,
                       "adjOpen":1.11,
                       "adjHigh":1.21,
                       "adjLow":1.01,
                       "adjClose":1.16,
                       "adjVolume":101
                     }
                   ]
                   """;
        using var httpClient = new HttpClient(new StubHandler(json));
        var adapter = new TiingoDataAdapter(httpClient, new TiingoDataAdapterOptions { ApiToken = "token" });
        var symbol = new Symbol("EURUSD");

        var bars = new List<DomainOhlcv>();
        await foreach (var bar in adapter.ReadDailyBarsAsync(
                           new MarketDataWindow(symbol, new DateTime(2026, 1, 26, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 1, 27, 0, 0, 0, DateTimeKind.Utc)),
                           CancellationToken.None))
        {
            bars.Add(bar);
        }

        Assert.Single(bars);
        Assert.Equal(symbol, bars[0].Symbol);
        Assert.Equal(DateTimeKind.Utc, bars[0].TimestampUtc.Kind);
        Assert.True(bars[0].IsAdjusted);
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

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _payload;

        public StubHandler(string payload)
        {
            _payload = payload;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(_payload, Encoding.UTF8, "application/json")
            });
    }
}
