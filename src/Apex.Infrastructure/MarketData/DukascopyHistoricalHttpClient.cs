using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using Apex.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Apex.Infrastructure.MarketData;

public sealed class DukascopyHistoricalHttpClient : IDukascopyHistoricalClient
{
    private readonly HttpClient _httpClient;
    private readonly DukascopyHistoricalClientOptions _options;
    private readonly ILogger<DukascopyHistoricalHttpClient> _logger;

    public DukascopyHistoricalHttpClient(
        HttpClient httpClient,
        DukascopyHistoricalClientOptions options,
        ILogger<DukascopyHistoricalHttpClient> logger)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger;
        if (_httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
        }
    }

    public async Task<DukascopyDownloadPayload> DownloadTickPayloadAsync(
        Symbol symbol,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        if (endUtc < startUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(endUtc), "EndUtc must be greater than or equal to StartUtc.");
        }

        var requestUri = BuildTickUri(symbol, startUtc, endUtc);
        var backoff = TimeSpan.FromMilliseconds(Math.Max(1, _options.InitialBackoffMs));
        var maxBackoff = TimeSpan.FromSeconds(5);
        Exception? last = null;
        for (var attempt = 1; attempt <= _options.MaxRetries + 1; attempt++)
        {
            using var linkedTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedTimeout.CancelAfter(TimeSpan.FromMilliseconds(Math.Max(1, _options.RequestTimeoutMs)));
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linkedTimeout.Token)
                    .ConfigureAwait(false);

                if ((int)response.StatusCode >= 500 && attempt <= _options.MaxRetries)
                {
                    _logger.LogWarning(
                        "Dukascopy temporary failure {StatusCode} on attempt {Attempt}/{TotalAttempts} for {Uri}.",
                        (int)response.StatusCode,
                        attempt,
                        _options.MaxRetries + 1,
                        requestUri);
                    await Task.Delay(backoff, cancellationToken).ConfigureAwait(false);
                    backoff = HttpRetryBackoff.NextExponential(backoff, maxBackoff);
                    continue;
                }

                if (response.StatusCode == (HttpStatusCode)429 && attempt <= _options.MaxRetries)
                {
                    var retryAfter = response.Headers.RetryAfter?.Delta ?? backoff;
                    _logger.LogWarning(
                        "Dukascopy rate-limited on attempt {Attempt}/{TotalAttempts}; retrying in {RetryAfterMs}ms.",
                        attempt,
                        _options.MaxRetries + 1,
                        retryAfter.TotalMilliseconds);
                    await Task.Delay(retryAfter, cancellationToken).ConfigureAwait(false);
                    backoff = HttpRetryBackoff.NextExponential(backoff, maxBackoff);
                    continue;
                }

                response.EnsureSuccessStatusCode();
                var content = await response.Content.ReadAsByteArrayAsync(linkedTimeout.Token).ConfigureAwait(false);
                var checksum = response.Headers.TryGetValues("X-Content-Sha256", out var values)
                    ? values.FirstOrDefault()
                    : null;
                if (_options.VerifyChecksum && string.IsNullOrWhiteSpace(checksum))
                {
                    throw new InvalidDataException("Dukascopy payload checksum header is required when checksum verification is enabled.");
                }

                if (_options.VerifyChecksum)
                {
                    ValidateChecksum(content, checksum!);
                }

                _logger.LogInformation(
                    "Downloaded Dukascopy payload from {Uri}; bytes={Bytes}; attempts={Attempts}.",
                    requestUri,
                    content.Length,
                    attempt);
                return new DukascopyDownloadPayload(content, checksum, attempt, requestUri);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && attempt <= _options.MaxRetries)
            {
                last = new TimeoutException("Dukascopy request timed out.");
                _logger.LogWarning(
                    "Dukascopy timeout on attempt {Attempt}/{TotalAttempts} for {Uri}.",
                    attempt,
                    _options.MaxRetries + 1,
                    requestUri);
                await Task.Delay(backoff, cancellationToken).ConfigureAwait(false);
                backoff = HttpRetryBackoff.NextExponential(backoff, maxBackoff);
            }
            catch (HttpRequestException ex) when (attempt <= _options.MaxRetries)
            {
                last = ex;
                _logger.LogWarning(
                    ex,
                    "Dukascopy request failed on attempt {Attempt}/{TotalAttempts} for {Uri}.",
                    attempt,
                    _options.MaxRetries + 1,
                    requestUri);
                await Task.Delay(backoff, cancellationToken).ConfigureAwait(false);
                backoff = HttpRetryBackoff.NextExponential(backoff, maxBackoff);
            }
        }

        throw new InvalidOperationException("Dukascopy download failed after retries.", last);
    }

    internal Uri BuildTickUri(Symbol symbol, DateTime startUtc, DateTime endUtc)
    {
        var path = _options.TickPath.StartsWith("/", StringComparison.Ordinal)
            ? _options.TickPath
            : "/" + _options.TickPath;
        var builder = new UriBuilder(new Uri(_httpClient.BaseAddress!, path))
        {
            Query = string.Create(
                CultureInfo.InvariantCulture,
                $"symbol={Uri.EscapeDataString(symbol.Value)}&startUtc={Uri.EscapeDataString(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture))}&endUtc={Uri.EscapeDataString(DateTime.SpecifyKind(endUtc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture))}")
        };
        return builder.Uri;
    }

    private static void ValidateChecksum(byte[] bytes, string expectedHex)
    {
        using var sha = SHA256.Create();
        var actual = Convert.ToHexString(sha.ComputeHash(bytes));
        if (!string.Equals(actual, expectedHex, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Dukascopy payload checksum mismatch.");
        }
    }
}
