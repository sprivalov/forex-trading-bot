using System.Text.Json;
using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.MarketData;

public sealed class FileTimeSeriesRepository : ITimeSeriesRepository
{
    private readonly string _ticksPath;
    private readonly string _barsPath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    public FileTimeSeriesRepository(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _ticksPath = Path.Combine(dataDirectory, "ticks.json");
        _barsPath = Path.Combine(dataDirectory, "daily-bars.json");
    }

    public async Task UpsertTicksAsync(Symbol symbol, MarketDataSource source, IReadOnlyList<DomainTick> ticks, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadTicksAsync(cancellationToken).ConfigureAwait(false);
            foreach (var tick in ticks)
            {
                var utc = DateTime.SpecifyKind(tick.TimestampUtc, DateTimeKind.Utc);
                map[BuildTickKey(symbol, source, utc)] = tick with { TimestampUtc = utc };
            }

            await SaveTicksAsync(map, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpsertDailyBarsAsync(Symbol symbol, MarketDataSource source, IReadOnlyList<DomainOhlcv> bars, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadBarsAsync(cancellationToken).ConfigureAwait(false);
            foreach (var bar in bars)
            {
                var utc = DateTime.SpecifyKind(bar.TimestampUtc, DateTimeKind.Utc);
                map[BuildBarKey(symbol, source, utc)] = bar with { TimestampUtc = utc };
            }

            await SaveBarsAsync(map, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<DomainTick>> ReadTicksAsync(
        Symbol symbol,
        MarketDataSource source,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadTicksAsync(cancellationToken).ConfigureAwait(false);
            return map
                .Where(x =>
                {
                    var key = ParseTickKey(x.Key);
                    return key.Symbol == symbol.Value &&
                           key.Source == source &&
                           key.TimestampUtc >= startUtc &&
                           key.TimestampUtc <= endUtc;
                })
                .OrderBy(x => x.Value.TimestampUtc)
                .Select(x => x.Value)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteTicksAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        IReadOnlyList<DateTime> timestampsUtc,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadTicksAsync(cancellationToken).ConfigureAwait(false);
            foreach (var timestamp in timestampsUtc)
            {
                map.Remove(BuildTickKey(symbol, source, DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)));
            }

            await SaveTicksAsync(map, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<DomainOhlcv>> ReadDailyBarsAsync(
        Symbol symbol,
        MarketDataSource source,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadBarsAsync(cancellationToken).ConfigureAwait(false);
            return map
                .Where(x =>
                {
                    var key = ParseBarKey(x.Key);
                    return key.Symbol == symbol.Value &&
                           key.Source == source &&
                           key.TimestampUtc >= startUtc &&
                           key.TimestampUtc <= endUtc;
                })
                .OrderBy(x => x.Value.TimestampUtc)
                .Select(x => x.Value)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteDailyBarsAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DateTime> timestampsUtc,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadBarsAsync(cancellationToken).ConfigureAwait(false);
            foreach (var timestamp in timestampsUtc)
            {
                map.Remove(BuildBarKey(symbol, source, DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)));
            }

            await SaveBarsAsync(map, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<DomainOhlcv>> ReadLatestDailyBarsAsync(
        Symbol symbol,
        int limit,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var boundedLimit = Math.Max(1, limit);
            var map = await LoadBarsAsync(cancellationToken).ConfigureAwait(false);
            return map
                .Where(x => ParseBarKey(x.Key).Symbol == symbol.Value)
                .OrderByDescending(x => x.Value.TimestampUtc)
                .ThenByDescending(x => x.Value.Symbol.Value, StringComparer.Ordinal)
                .Take(boundedLimit)
                .Select(x => x.Value)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<string, DomainTick>> LoadTicksAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_ticksPath))
        {
            return new Dictionary<string, DomainTick>(StringComparer.Ordinal);
        }

        await using var fs = File.OpenRead(_ticksPath);
        var map = await JsonSerializer.DeserializeAsync<Dictionary<string, DomainTick>>(fs, _jsonOptions, cancellationToken).ConfigureAwait(false);
        return map ?? new Dictionary<string, DomainTick>(StringComparer.Ordinal);
    }

    private async Task<Dictionary<string, DomainOhlcv>> LoadBarsAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_barsPath))
        {
            return new Dictionary<string, DomainOhlcv>(StringComparer.Ordinal);
        }

        await using var fs = File.OpenRead(_barsPath);
        var map = await JsonSerializer.DeserializeAsync<Dictionary<string, DomainOhlcv>>(fs, _jsonOptions, cancellationToken).ConfigureAwait(false);
        return map ?? new Dictionary<string, DomainOhlcv>(StringComparer.Ordinal);
    }

    private async Task SaveTicksAsync(Dictionary<string, DomainTick> map, CancellationToken cancellationToken)
    {
        await SaveAtomicallyAsync(_ticksPath, map, cancellationToken).ConfigureAwait(false);
    }

    private async Task SaveBarsAsync(Dictionary<string, DomainOhlcv> map, CancellationToken cancellationToken)
    {
        await SaveAtomicallyAsync(_barsPath, map, cancellationToken).ConfigureAwait(false);
    }

    private static string BuildTickKey(Symbol symbol, MarketDataSource source, DateTime timestampUtc)
        => $"{symbol.Value}|{source}|{DateTime.SpecifyKind(timestampUtc, DateTimeKind.Utc):O}";

    private static string BuildBarKey(Symbol symbol, MarketDataSource source, DateTime timestampUtc)
        => $"{symbol.Value}|{source}|{DateTime.SpecifyKind(timestampUtc, DateTimeKind.Utc):O}";

    private static (string Symbol, MarketDataSource Source, DateTime TimestampUtc) ParseTickKey(string key)
    {
        var parts = key.Split('|', 3);
        return (parts[0], Enum.Parse<MarketDataSource>(parts[1]), DateTime.Parse(parts[2], null, System.Globalization.DateTimeStyles.RoundtripKind));
    }

    private static (string Symbol, MarketDataSource Source, DateTime TimestampUtc) ParseBarKey(string key)
    {
        var parts = key.Split('|', 3);
        return (parts[0], Enum.Parse<MarketDataSource>(parts[1]), DateTime.Parse(parts[2], null, System.Globalization.DateTimeStyles.RoundtripKind));
    }

    private async Task SaveAtomicallyAsync<T>(
        string destinationPath,
        Dictionary<string, T> payload,
        CancellationToken cancellationToken)
    {
        var tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
        await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true))
        {
            await JsonSerializer.SerializeAsync(fs, payload, _jsonOptions, cancellationToken).ConfigureAwait(false);
            await fs.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        if (File.Exists(destinationPath))
        {
            File.Replace(tempPath, destinationPath, destinationBackupFileName: null, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(tempPath, destinationPath, overwrite: false);
        }
    }
}
