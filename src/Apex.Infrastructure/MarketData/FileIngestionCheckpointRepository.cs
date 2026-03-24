using System.Text.Json;
using Apex.Application.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.MarketData;

public sealed class FileIngestionCheckpointRepository : IIngestionCheckpointRepository
{
    private readonly string _storagePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    public FileIngestionCheckpointRepository(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _storagePath = Path.Combine(dataDirectory, "ingestion-checkpoints.json");
    }

    public async Task<DateTime?> GetWatermarkUtcAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadAsync(cancellationToken).ConfigureAwait(false);
            return map.TryGetValue(BuildKey(symbol, source, timeframe), out var watermark)
                ? DateTime.SpecifyKind(watermark, DateTimeKind.Utc)
                : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveWatermarkUtcAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        DateTime watermarkUtc,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadAsync(cancellationToken).ConfigureAwait(false);
            map[BuildKey(symbol, source, timeframe)] = DateTime.SpecifyKind(watermarkUtc, DateTimeKind.Utc);
            await SaveAsync(map, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<IngestionCheckpointStatus>> ListWatermarksAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadAsync(cancellationToken).ConfigureAwait(false);
            var rows = map
                .Select(x =>
                {
                    var parsed = ParseKey(x.Key);
                    return new IngestionCheckpointStatus(
                        new Symbol(parsed.Symbol),
                        parsed.Source,
                        parsed.Timeframe,
                        DateTime.SpecifyKind(x.Value, DateTimeKind.Utc));
                })
                .OrderBy(x => x.Symbol.Value, StringComparer.Ordinal)
                .ThenBy(x => x.Source)
                .ThenBy(x => x.Timeframe)
                .ToArray();
            return rows;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<string, DateTime>> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_storagePath))
        {
            return new Dictionary<string, DateTime>(StringComparer.Ordinal);
        }

        await using var fs = File.OpenRead(_storagePath);
        var map = await JsonSerializer.DeserializeAsync<Dictionary<string, DateTime>>(fs, _jsonOptions, cancellationToken)
            .ConfigureAwait(false);
        return map ?? new Dictionary<string, DateTime>(StringComparer.Ordinal);
    }

    private async Task SaveAsync(Dictionary<string, DateTime> map, CancellationToken cancellationToken)
    {
        var tempPath = $"{_storagePath}.{Guid.NewGuid():N}.tmp";
        await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true))
        {
            await JsonSerializer.SerializeAsync(fs, map, _jsonOptions, cancellationToken).ConfigureAwait(false);
            await fs.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        if (File.Exists(_storagePath))
        {
            File.Replace(tempPath, _storagePath, destinationBackupFileName: null, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(tempPath, _storagePath, overwrite: false);
        }
    }

    private static string BuildKey(Symbol symbol, MarketDataSource source, MarketDataTimeframe timeframe)
        => $"{symbol.Value}|{source}|{timeframe}";

    private static (string Symbol, MarketDataSource Source, MarketDataTimeframe Timeframe) ParseKey(string key)
    {
        var parts = key.Split('|', 3);
        return (
            parts[0],
            Enum.Parse<MarketDataSource>(parts[1]),
            Enum.Parse<MarketDataTimeframe>(parts[2]));
    }
}
