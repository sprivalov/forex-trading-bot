using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.MarketData;

public sealed class TiingoDataAdapter : IMarketDataProvider
{
    private readonly HttpClient _httpClient;
    private readonly TiingoDataAdapterOptions _options;
    private readonly SemaphoreSlim _rateGate = new(1, 1);
    private readonly object _rateSync = new();
    private DateTime _nextRequestAllowedUtc = DateTime.MinValue;
    private int _consecutiveFailures;
    private DateTime _circuitOpenUntilUtc;
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(5);

    public TiingoDataAdapter(HttpClient httpClient, TiingoDataAdapterOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ApiToken))
        {
            throw new ArgumentException("Tiingo API token must be configured.", nameof(options));
        }

        _httpClient = httpClient;
        _options = options;
        if (_httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = new Uri("https://api.tiingo.com", UriKind.Absolute);
        }
    }

    public MarketDataSource Source => MarketDataSource.Secondary;

    public IAsyncEnumerable<DomainTick> ReadTicksAsync(MarketDataWindow window, CancellationToken cancellationToken)
        => throw new NotSupportedException("Tiingo adapter supports daily bars only. Tick ingestion is delegated to Dukascopy.");

    public async IAsyncEnumerable<DomainOhlcv> ReadDailyBarsAsync(
        MarketDataWindow window,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var bars = await ExecuteWithResilienceAsync(
            async ct =>
            {
                await WaitForRateSlotAsync(ct).ConfigureAwait(false);

                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"/tiingo/daily/{window.Symbol.Value}/prices?startDate={window.StartUtc:yyyy-MM-dd}&endDate={window.EndUtc:yyyy-MM-dd}");
                request.Headers.Authorization = new AuthenticationHeaderValue("Token", _options.ApiToken);
                using var response = await _httpClient.SendAsync(request, ct).ConfigureAwait(false);
                if (response.StatusCode == (HttpStatusCode)429)
                {
                    throw new TiingoRetryAfterException(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(1));
                }

                response.EnsureSuccessStatusCode();
                await using var contentStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                var rows = await JsonSerializer.DeserializeAsync<List<TiingoDailyRow>>(
                    contentStream,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                    ct).ConfigureAwait(false);
                return rows ?? new List<TiingoDailyRow>();
            },
            cancellationToken).ConfigureAwait(false);

        foreach (var row in bars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var utcDate = ParseDateUtc(row.Date);
            yield return new DomainOhlcv(
                window.Symbol,
                row.AdjOpen ?? row.Open,
                row.AdjHigh ?? row.High,
                row.AdjLow ?? row.Low,
                row.AdjClose ?? row.Close,
                row.AdjVolume ?? row.Volume,
                utcDate,
                row.AdjClose.HasValue || row.AdjHigh.HasValue || row.AdjLow.HasValue || row.AdjOpen.HasValue);
        }
    }

    private async Task<T> ExecuteWithResilienceAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        if (_circuitOpenUntilUtc > DateTime.UtcNow)
        {
            throw new InvalidOperationException("Tiingo adapter circuit breaker is open.");
        }

        var delay = _options.InitialBackoff;
        Exception? lastException = null;
        for (var attempt = 0; attempt <= _options.MaxRetries; attempt++)
        {
            try
            {
                var result = await operation(cancellationToken).ConfigureAwait(false);
                _consecutiveFailures = 0;
                return result;
            }
            catch (TiingoRetryAfterException retryAfter) when (attempt < _options.MaxRetries)
            {
                lastException = retryAfter;
                await Task.Delay(retryAfter.Delay, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex) when (attempt < _options.MaxRetries)
            {
                lastException = ex;
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                delay = HttpRetryBackoff.NextExponential(delay, MaxBackoff);
            }
            catch (TaskCanceledException ex) when (attempt < _options.MaxRetries && !cancellationToken.IsCancellationRequested)
            {
                lastException = ex;
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                delay = HttpRetryBackoff.NextExponential(delay, MaxBackoff);
            }
            catch (Exception ex)
            {
                lastException = ex;
                break;
            }
        }

        _consecutiveFailures++;
        if (_consecutiveFailures >= _options.CircuitBreakerFailureThreshold)
        {
            _circuitOpenUntilUtc = DateTime.UtcNow.Add(_options.CircuitBreakerBreakDuration);
            _consecutiveFailures = 0;
        }

        throw new InvalidOperationException("Tiingo adapter failed after retries.", lastException);
    }

    private static DateTime ParseDateUtc(string raw)
    {
        if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
        {
            return DateTime.SpecifyKind(dto.UtcDateTime, DateTimeKind.Utc);
        }

        var parsed = DateTime.Parse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        return DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
    }

    private async Task WaitForRateSlotAsync(CancellationToken cancellationToken)
    {
        await _rateGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = DateTime.UtcNow;
            DateTime nextAllowed;
            lock (_rateSync)
            {
                nextAllowed = _nextRequestAllowedUtc;
            }

            if (nextAllowed > now)
            {
                await Task.Delay(nextAllowed - now, cancellationToken).ConfigureAwait(false);
            }

            var intervalMs = Math.Max(1, (int)Math.Ceiling(1000d / Math.Max(1, _options.MaxRequestsPerSecond)));
            lock (_rateSync)
            {
                _nextRequestAllowedUtc = DateTime.UtcNow.AddMilliseconds(intervalMs);
            }
        }
        finally
        {
            _rateGate.Release();
        }
    }

    private sealed class TiingoRetryAfterException : Exception
    {
        public TiingoRetryAfterException(TimeSpan delay) => Delay = delay;
        public TimeSpan Delay { get; }
    }

    private sealed class TiingoDailyRow
    {
        public required string Date { get; init; }
        public decimal Open { get; init; }
        public decimal High { get; init; }
        public decimal Low { get; init; }
        public decimal Close { get; init; }
        public decimal Volume { get; init; }
        public decimal? AdjOpen { get; init; }
        public decimal? AdjHigh { get; init; }
        public decimal? AdjLow { get; init; }
        public decimal? AdjClose { get; init; }
        public decimal? AdjVolume { get; init; }
    }
}

public sealed class TiingoDataAdapterOptions
{
    public bool UseMock { get; init; }
    public string FixtureDirectory { get; init; } = "data/fixtures/tiingo";
    public string ApiToken { get; init; } = string.Empty;
    public int MaxRetries { get; init; } = 3;
    public TimeSpan InitialBackoff { get; init; } = TimeSpan.FromMilliseconds(200);
    public int MaxRequestsPerSecond { get; init; } = 5;
    public int CircuitBreakerFailureThreshold { get; init; } = 5;
    public TimeSpan CircuitBreakerBreakDuration { get; init; } = TimeSpan.FromSeconds(10);
}
