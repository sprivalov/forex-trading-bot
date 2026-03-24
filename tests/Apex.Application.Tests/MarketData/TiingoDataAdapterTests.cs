using System.Net;
using System.Net.Http;
using System.Text;
using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;

namespace Apex.Application.Tests.MarketData;

public sealed class TiingoDataAdapterTests
{
    [Fact]
    public void Constructor_Throws_WhenApiTokenMissing()
    {
        using var httpClient = new HttpClient(new StubHandler(HttpStatusCode.OK, "[]"));
        Assert.Throws<ArgumentException>(() => new TiingoDataAdapter(
            httpClient,
            new TiingoDataAdapterOptions { ApiToken = string.Empty }));
    }

    [Fact]
    public async Task ReadTicksAsync_ThrowsNotSupported()
    {
        using var httpClient = new HttpClient(new StubHandler(HttpStatusCode.OK, "[]"));
        var adapter = new TiingoDataAdapter(httpClient, new TiingoDataAdapterOptions { ApiToken = "token" });
        var window = new MarketDataWindow(
            new Symbol("AAPL"),
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 21, 0, 0, 0, DateTimeKind.Utc));

        var error = await Assert.ThrowsAsync<NotSupportedException>(async () =>
        {
            await foreach (var _ in adapter.ReadTicksAsync(window, CancellationToken.None))
            {
            }
        });
        Assert.Contains("daily", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReadDailyBarsAsync_UsesAdjustedValues_WhenPresent()
    {
        var json = """
                   [
                     {
                       "date":"2026-03-20T00:00:00-04:00",
                       "open":100.0,
                       "high":110.0,
                       "low":95.0,
                       "close":105.0,
                       "volume":1000.0,
                       "adjOpen":99.0,
                       "adjHigh":109.0,
                       "adjLow":94.0,
                       "adjClose":104.0,
                       "adjVolume":1100.0
                     }
                   ]
                   """;
        using var httpClient = new HttpClient(new StubHandler(HttpStatusCode.OK, json));
        var adapter = new TiingoDataAdapter(httpClient, new TiingoDataAdapterOptions { ApiToken = "secret-token" });
        var window = new MarketDataWindow(
            new Symbol("AAPL"),
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 21, 0, 0, 0, DateTimeKind.Utc));

        var bars = new List<DomainOhlcv>();
        await foreach (var bar in adapter.ReadDailyBarsAsync(window, CancellationToken.None))
        {
            bars.Add(bar);
        }

        Assert.Single(bars);
        Assert.True(bars[0].IsAdjusted);
        Assert.Equal(104.0m, bars[0].Close);
        Assert.Equal(DateTimeKind.Utc, bars[0].TimestampUtc.Kind);
    }

    [Fact]
    public async Task ReadDailyBarsAsync_PreservesInnerException_WhenRetriesExhausted()
    {
        using var httpClient = new HttpClient(new StubHandler(HttpStatusCode.InternalServerError, "[]"));
        var adapter = new TiingoDataAdapter(httpClient, new TiingoDataAdapterOptions
        {
            ApiToken = "secret-token",
            MaxRetries = 0
        });
        var window = new MarketDataWindow(
            new Symbol("AAPL"),
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 21, 0, 0, 0, DateTimeKind.Utc));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var _ in adapter.ReadDailyBarsAsync(window, CancellationToken.None))
            {
            }
        });

        Assert.NotNull(error.InnerException);
        Assert.IsType<HttpRequestException>(error.InnerException);
    }

    [Fact]
    public async Task ReadDailyBarsAsync_HonorsRetryAfterCooldown()
    {
        var handler = new SequenceHandler(
            new HttpResponseMessage((HttpStatusCode)429)
            {
                Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMilliseconds(200)) }
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[]", Encoding.UTF8, "application/json")
            });
        using var httpClient = new HttpClient(handler);
        var adapter = new TiingoDataAdapter(httpClient, new TiingoDataAdapterOptions
        {
            ApiToken = "secret-token",
            MaxRetries = 1
        });
        var window = new MarketDataWindow(
            new Symbol("AAPL"),
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 21, 0, 0, 0, DateTimeKind.Utc));

        var started = DateTime.UtcNow;
        await foreach (var _ in adapter.ReadDailyBarsAsync(window, CancellationToken.None))
        {
        }

        var elapsedMs = (DateTime.UtcNow - started).TotalMilliseconds;
        Assert.True(elapsedMs >= 180, $"Expected >= 180ms, got {elapsedMs}ms");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly string _payload;

        public StubHandler(HttpStatusCode statusCode, string payload)
        {
            _statusCode = statusCode;
            _payload = payload;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_payload, Encoding.UTF8, "application/json")
            });
    }

    private sealed class SequenceHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses;

        public SequenceHandler(params HttpResponseMessage[] responses)
        {
            _responses = new Queue<HttpResponseMessage>(responses);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_responses.Dequeue());
    }
}
