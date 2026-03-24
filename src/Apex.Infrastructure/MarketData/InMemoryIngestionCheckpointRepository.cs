using Apex.Application.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.MarketData;

public sealed class InMemoryIngestionCheckpointRepository : IIngestionCheckpointRepository
{
    private readonly Dictionary<(string Symbol, MarketDataSource Source, MarketDataTimeframe Timeframe), DateTime> _watermarks =
        new();

    public Task<DateTime?> GetWatermarkUtcAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        CancellationToken cancellationToken)
    {
        if (_watermarks.TryGetValue((symbol.Value, source, timeframe), out var watermark))
        {
            return Task.FromResult<DateTime?>(watermark);
        }

        return Task.FromResult<DateTime?>(null);
    }

    public Task SaveWatermarkUtcAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        DateTime watermarkUtc,
        CancellationToken cancellationToken)
    {
        _watermarks[(symbol.Value, source, timeframe)] = DateTime.SpecifyKind(watermarkUtc, DateTimeKind.Utc);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<IngestionCheckpointStatus>> ListWatermarksAsync(CancellationToken cancellationToken)
    {
        var rows = _watermarks
            .OrderBy(x => x.Key.Symbol, StringComparer.Ordinal)
            .ThenBy(x => x.Key.Source)
            .ThenBy(x => x.Key.Timeframe)
            .Select(x => new IngestionCheckpointStatus(
                new Symbol(x.Key.Symbol),
                x.Key.Source,
                x.Key.Timeframe,
                DateTime.SpecifyKind(x.Value, DateTimeKind.Utc)))
            .ToArray();
        return Task.FromResult<IReadOnlyList<IngestionCheckpointStatus>>(rows);
    }
}
