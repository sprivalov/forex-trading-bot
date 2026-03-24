using System.Globalization;
using System.Text.Json;
using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Apex.Infrastructure.MarketData;

public sealed class FixtureTiingoDataAdapter : IMarketDataProvider
{
    private const decimal SyntheticOpenBase = 1.09500m;
    private const decimal SyntheticOpenIncrement = 0.00100m;
    private const decimal SyntheticHighOffset = 0.00500m;
    private const decimal SyntheticLowOffset = 0.00300m;
    private const decimal SyntheticCloseOffset = 0.00200m;
    private const decimal SyntheticVolume = 50000m;

    private readonly string _fixtureDirectory;
    private readonly ILogger<FixtureTiingoDataAdapter> _logger;

    public FixtureTiingoDataAdapter(string fixtureDirectory, ILogger<FixtureTiingoDataAdapter> logger)
    {
        if (string.IsNullOrWhiteSpace(fixtureDirectory))
        {
            throw new ArgumentException("Fixture directory must not be null or empty.", nameof(fixtureDirectory));
        }
        _fixtureDirectory = fixtureDirectory;
        _logger = logger;
    }

    public MarketDataSource Source => MarketDataSource.Secondary;

    public IAsyncEnumerable<DomainTick> ReadTicksAsync(MarketDataWindow window, CancellationToken cancellationToken)
        => throw new NotSupportedException("Tiingo adapter supports daily bars only. Tick ingestion is delegated to Dukascopy.");

    public async IAsyncEnumerable<DomainOhlcv> ReadDailyBarsAsync(
        MarketDataWindow window,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ValidateSymbolForPath(window.Symbol.Value, nameof(window));

        var path = Path.Combine(_fixtureDirectory, window.Symbol.Value, "tiingo-daily.json");
        var fullPath = Path.GetFullPath(path);
        var fixtureRoot = Path.GetFullPath(_fixtureDirectory);
        if (!fullPath.StartsWith(fixtureRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Symbol yields path outside fixture directory.", nameof(window));
        }

        List<TiingoFixtureRow>? rows = null;
        if (File.Exists(path))
        {
            try
            {
                await using var stream = File.OpenRead(path);
                rows = await JsonSerializer.DeserializeAsync<List<TiingoFixtureRow>>(
                    stream,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to read or deserialize fixture file {Path}. Falling back to synthetic bars.", path);
                rows = null;
            }
        }

        var startUtc = DateTime.SpecifyKind(window.StartUtc.Date, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(window.EndUtc.Date, DateTimeKind.Utc);

        if (rows is { Count: > 0 })
        {
            _logger.LogDebug("Served fixture file {Path} for {Symbol}", path, window.Symbol.Value);
            foreach (var row in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryParseDateUtc(row.Date, out var utcDate))
                {
                    _logger.LogWarning("Skipping row with invalid date [{Date}] in fixture {Path}", row.Date, path);
                    continue;
                }
                if (utcDate < startUtc || utcDate > endUtc)
                {
                    continue;
                }

                yield return new DomainOhlcv(
                    window.Symbol,
                    row.Open,
                    row.High,
                    row.Low,
                    row.Close,
                    row.Volume,
                    utcDate,
                    IsAdjusted: false);
            }
            yield break;
        }

        _logger.LogDebug(
            "Served synthetic daily bars for {Symbol} {Start:yyyy-MM-dd} to {End:yyyy-MM-dd}",
            window.Symbol.Value,
            startUtc,
            endUtc);
        var dayIndex = 0;
        for (var d = startUtc; d <= endUtc; d = d.AddDays(1), dayIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var open = SyntheticOpenBase + (dayIndex * SyntheticOpenIncrement);
            var high = open + SyntheticHighOffset;
            var low = open - SyntheticLowOffset;
            var close = open + SyntheticCloseOffset;
            var timestamp = DateTime.SpecifyKind(d, DateTimeKind.Utc);
            yield return new DomainOhlcv(
                window.Symbol,
                open,
                high,
                low,
                close,
                SyntheticVolume,
                timestamp,
                IsAdjusted: false);
        }
    }

    private static void ValidateSymbolForPath(string symbolValue, string paramName)
    {
        if (string.IsNullOrWhiteSpace(symbolValue) ||
            symbolValue.Contains("..", StringComparison.Ordinal) ||
            symbolValue.IndexOfAny(['/', '\\']) >= 0)
        {
            throw new ArgumentException("Symbol must not be empty or contain path separators or traversal.", paramName);
        }
    }

    private static bool TryParseDateUtc(string raw, out DateTime utcDate)
    {
        utcDate = default;
        if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
        {
            utcDate = DateTime.SpecifyKind(dto.UtcDateTime.Date, DateTimeKind.Utc);
            return true;
        }
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
        {
            utcDate = DateTime.SpecifyKind(parsed.Date, DateTimeKind.Utc);
            return true;
        }
        return false;
    }

    private sealed class TiingoFixtureRow
    {
        public required string Date { get; init; }
        public decimal Open { get; init; }
        public decimal High { get; init; }
        public decimal Low { get; init; }
        public decimal Close { get; init; }
        public decimal Volume { get; init; }
    }
}
