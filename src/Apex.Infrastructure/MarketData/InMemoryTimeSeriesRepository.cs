using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.MarketData;

public sealed class InMemoryTimeSeriesRepository : ITimeSeriesRepository
{
    private readonly Dictionary<(string Symbol, MarketDataSource Source, MarketDataTimeframe Timeframe, DateTime TimestampUtc), DomainTick> _ticks = new();
    private readonly Dictionary<(string Symbol, MarketDataSource Source, DateTime TimestampUtc), DomainOhlcv> _dailyBars = new();

    public Task UpsertTicksAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainTick> ticks,
        CancellationToken cancellationToken)
    {
        foreach (var tick in ticks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var utc = DateTime.SpecifyKind(tick.TimestampUtc, DateTimeKind.Utc);
            _ticks[(symbol.Value, source, MarketDataTimeframe.Tick, utc)] = tick with { TimestampUtc = utc };
        }

        return Task.CompletedTask;
    }

    public Task UpsertDailyBarsAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainOhlcv> bars,
        CancellationToken cancellationToken)
    {
        foreach (var bar in bars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var utc = DateTime.SpecifyKind(bar.TimestampUtc, DateTimeKind.Utc);
            _dailyBars[(symbol.Value, source, utc)] = bar with { TimestampUtc = utc };
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DomainTick>> ReadTicksAsync(
        Symbol symbol,
        MarketDataSource source,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        var items = _ticks
            .Where(x => x.Key.Symbol == symbol.Value &&
                        x.Key.Source == source &&
                        x.Key.Timeframe == MarketDataTimeframe.Tick &&
                        x.Key.TimestampUtc >= startUtc &&
                        x.Key.TimestampUtc <= endUtc)
            .OrderBy(x => x.Key.TimestampUtc)
            .Select(x => x.Value)
            .ToArray();
        return Task.FromResult<IReadOnlyList<DomainTick>>(items);
    }

    public Task DeleteTicksAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        IReadOnlyList<DateTime> timestampsUtc,
        CancellationToken cancellationToken)
    {
        foreach (var timestamp in timestampsUtc)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var utc = DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
            _ticks.Remove((symbol.Value, source, timeframe, utc));
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DomainOhlcv>> ReadDailyBarsAsync(
        Symbol symbol,
        MarketDataSource source,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        var items = _dailyBars
            .Where(x => x.Key.Symbol == symbol.Value &&
                        x.Key.Source == source &&
                        x.Key.TimestampUtc >= startUtc &&
                        x.Key.TimestampUtc <= endUtc)
            .OrderBy(x => x.Key.TimestampUtc)
            .Select(x => x.Value)
            .ToArray();
        return Task.FromResult<IReadOnlyList<DomainOhlcv>>(items);
    }

    public Task DeleteDailyBarsAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DateTime> timestampsUtc,
        CancellationToken cancellationToken)
    {
        foreach (var timestamp in timestampsUtc)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var utc = DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
            _dailyBars.Remove((symbol.Value, source, utc));
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DomainOhlcv>> ReadLatestDailyBarsAsync(
        Symbol symbol,
        int limit,
        CancellationToken cancellationToken)
    {
        var boundedLimit = Math.Max(1, limit);
        var items = _dailyBars
            .Where(x => x.Key.Symbol == symbol.Value)
            .OrderByDescending(x => x.Key.TimestampUtc)
            .ThenByDescending(x => x.Key.Source)
            .Take(boundedLimit)
            .Select(x => x.Value)
            .ToArray();
        return Task.FromResult<IReadOnlyList<DomainOhlcv>>(items);
    }
}
