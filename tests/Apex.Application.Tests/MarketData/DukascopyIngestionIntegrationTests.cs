using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests.MarketData;

public sealed class DukascopyIngestionIntegrationTests
{
    [Fact]
    public async Task IngestAsync_UsesConcreteHttpClientPath_AndPersistsTicks()
    {
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        var end = start.AddHours(1);
        var bytes = CreateCompressedPayload([
            $"{new DateTimeOffset(start.AddMinutes(1)).ToUnixTimeMilliseconds()},1.1000,1.1002",
            $"{new DateTimeOffset(start.AddMinutes(2)).ToUnixTimeMilliseconds()},1.1001,1.1003"
        ]);
        using var handler = new StubHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(bytes)
            };
            response.Headers.Add("X-Content-Sha256", Convert.ToHexString(SHA256.HashData(bytes)));
            return response;
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test") };
        var dukClient = new DukascopyHistoricalHttpClient(
            http,
            new DukascopyHistoricalClientOptions { TickPath = "/ticks", MaxRetries = 0, VerifyChecksum = true },
            NullLogger<DukascopyHistoricalHttpClient>.Instance);
        var dukProvider = new DukascopyDataAdapter(dukClient, new DukascopyPayloadDecoder(), NullLogger<DukascopyDataAdapter>.Instance);
        var tiingoProvider = new StubBarProvider(symbol, start);
        var repo = new InMemoryTimeSeriesRepository();
        var checkpoints = new InMemoryIngestionCheckpointRepository();
        var coordinator = new IngestionPersistenceCoordinator(repo, checkpoints);
        var orchestrator = new HistoricalIngestionOrchestrator(dukProvider, tiingoProvider, coordinator, checkpoints);

        await orchestrator.IngestAsync(new MarketDataWindow(symbol, start, end), CancellationToken.None);

        var stored = await repo.ReadTicksAsync(symbol, MarketDataSource.Primary, start, end, CancellationToken.None);
        Assert.Equal(2, stored.Count);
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

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _next;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> next)
        {
            _next = next;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_next(request));
    }

    private sealed class StubBarProvider : IMarketDataProvider
    {
        private readonly DomainOhlcv _bar;

        public StubBarProvider(Symbol symbol, DateTime timestampUtc)
        {
            _bar = new DomainOhlcv(symbol, 1m, 2m, 1m, 2m, 100m, timestampUtc, true);
        }

        public MarketDataSource Source => MarketDataSource.Secondary;

        public IAsyncEnumerable<DomainTick> ReadTicksAsync(MarketDataWindow window, CancellationToken cancellationToken)
            => AsyncEnumerable.Empty<DomainTick>();

        public async IAsyncEnumerable<DomainOhlcv> ReadDailyBarsAsync(
            MarketDataWindow window,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (_bar.TimestampUtc >= window.StartUtc && _bar.TimestampUtc <= window.EndUtc)
            {
                yield return _bar;
            }

            await Task.Yield();
        }
    }
}
