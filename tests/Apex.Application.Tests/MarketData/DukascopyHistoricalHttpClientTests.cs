using System.Net;
using System.Security.Cryptography;
using System.Text;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests.MarketData;

public sealed class DukascopyHistoricalHttpClientTests
{
    [Fact]
    public async Task DownloadTickPayloadAsync_RetriesTransientFailure_AndReturnsPayload()
    {
        var attempts = 0;
        var payload = Encoding.UTF8.GetBytes("payload");
        using var handler = new StubHttpMessageHandler(_ =>
        {
            attempts++;
            if (attempts == 1)
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(payload)
            };
            response.Headers.Add("X-Content-Sha256", Convert.ToHexString(SHA256.HashData(payload)));
            return response;
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://example.test") };
        var sut = new DukascopyHistoricalHttpClient(
            client,
            new DukascopyHistoricalClientOptions { MaxRetries = 2, InitialBackoffMs = 1, TickPath = "/ticks" },
            NullLogger<DukascopyHistoricalHttpClient>.Instance);

        var result = await sut.DownloadTickPayloadAsync(
            new Symbol("EURUSD"),
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc),
            CancellationToken.None);

        Assert.Equal(2, attempts);
        Assert.Equal(2, result.Attempts);
        Assert.Equal(payload, result.Content);
        Assert.Contains("symbol=EURUSD", result.RequestUri.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DownloadTickPayloadAsync_Throws_WhenChecksumMismatch()
    {
        using var handler = new StubHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes("payload"))
            };
            response.Headers.Add("X-Content-Sha256", "BAD");
            return response;
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://example.test") };
        var sut = new DukascopyHistoricalHttpClient(
            client,
            new DukascopyHistoricalClientOptions { MaxRetries = 0, TickPath = "/ticks", VerifyChecksum = true },
            NullLogger<DukascopyHistoricalHttpClient>.Instance);

        await Assert.ThrowsAsync<InvalidDataException>(() => sut.DownloadTickPayloadAsync(
            new Symbol("EURUSD"),
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc),
            CancellationToken.None));
    }

    [Fact]
    public async Task DownloadTickPayloadAsync_Throws_WhenChecksumRequiredButHeaderMissing()
    {
        using var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes("payload"))
            });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://example.test") };
        var sut = new DukascopyHistoricalHttpClient(
            client,
            new DukascopyHistoricalClientOptions { MaxRetries = 0, TickPath = "/ticks", VerifyChecksum = true },
            NullLogger<DukascopyHistoricalHttpClient>.Instance);

        await Assert.ThrowsAsync<InvalidDataException>(() => sut.DownloadTickPayloadAsync(
            new Symbol("EURUSD"),
            new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc),
            CancellationToken.None));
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
}
