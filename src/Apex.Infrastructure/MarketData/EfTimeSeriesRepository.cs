using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData.Entities;
using Microsoft.EntityFrameworkCore;

namespace Apex.Infrastructure.MarketData;

public sealed class EfTimeSeriesRepository : ITimeSeriesRepository
{
    private const int MaxSaveRetries = 2;
    private readonly Func<MarketDataDbContext> _contextFactory;

    public EfTimeSeriesRepository(Func<MarketDataDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task UpsertTicksAsync(Symbol symbol, MarketDataSource source, IReadOnlyList<DomainTick> ticks, CancellationToken cancellationToken)
    {
        if (ticks.Count == 0)
        {
            return;
        }

        await UpsertTicksCoreAsync(symbol, source, ticks, cancellationToken).ConfigureAwait(false);
    }

    public async Task UpsertDailyBarsAsync(Symbol symbol, MarketDataSource source, IReadOnlyList<DomainOhlcv> bars, CancellationToken cancellationToken)
    {
        if (bars.Count == 0)
        {
            return;
        }

        await UpsertDailyBarsCoreAsync(symbol, source, bars, cancellationToken).ConfigureAwait(false);
    }

    private async Task UpsertTicksCoreAsync(Symbol symbol, MarketDataSource source, IReadOnlyList<DomainTick> ticks, CancellationToken cancellationToken)
    {
        var normalized = ticks
            .Select(x => x with { TimestampUtc = DateTime.SpecifyKind(x.TimestampUtc, DateTimeKind.Utc) })
            .ToArray();
        var minUtc = normalized.Min(x => x.TimestampUtc);
        var maxUtc = normalized.Max(x => x.TimestampUtc);
        var sourceValue = source.ToString();

        for (var attempt = 0; attempt < MaxSaveRetries; attempt++)
        {
            await using var db = _contextFactory();
            var existing = await db.Ticks
                .Where(x => x.Symbol == symbol.Value && x.Source == sourceValue && x.TimestampUtc >= minUtc && x.TimestampUtc <= maxUtc)
                .ToDictionaryAsync(x => x.TimestampUtc, cancellationToken)
                .ConfigureAwait(false);

            foreach (var tick in normalized)
            {
                if (existing.TryGetValue(tick.TimestampUtc, out var current))
                {
                    current.Bid = tick.Bid;
                    current.Ask = tick.Ask;
                }
                else
                {
                    db.Ticks.Add(new MarketDataTickEntity
                    {
                        Symbol = symbol.Value,
                        Source = sourceValue,
                        TimestampUtc = tick.TimestampUtc,
                        Bid = tick.Bid,
                        Ask = tick.Ask
                    });
                }
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (DbUpdateException) when (attempt < MaxSaveRetries - 1)
            {
                // Concurrent writer won unique index race; re-read and retry once.
            }
        }
    }

    private async Task UpsertDailyBarsCoreAsync(Symbol symbol, MarketDataSource source, IReadOnlyList<DomainOhlcv> bars, CancellationToken cancellationToken)
    {
        await using var db = _contextFactory();
        var normalized = bars
            .Select(x => x with { TimestampUtc = DateTime.SpecifyKind(x.TimestampUtc, DateTimeKind.Utc) })
            .ToArray();
        var minUtc = normalized.Min(x => x.TimestampUtc);
        var maxUtc = normalized.Max(x => x.TimestampUtc);
        var sourceValue = source.ToString();

        var existing = await db.DailyBars
            .Where(x => x.Symbol == symbol.Value && x.Source == sourceValue && x.TimestampUtc >= minUtc && x.TimestampUtc <= maxUtc)
            .ToDictionaryAsync(x => x.TimestampUtc, cancellationToken)
            .ConfigureAwait(false);

        foreach (var bar in normalized)
        {
            if (existing.TryGetValue(bar.TimestampUtc, out var current))
            {
                current.Open = bar.Open;
                current.High = bar.High;
                current.Low = bar.Low;
                current.Close = bar.Close;
                current.Volume = bar.Volume;
            }
            else
            {
                db.DailyBars.Add(new MarketDataDailyBarEntity
                {
                    Symbol = symbol.Value,
                    Source = sourceValue,
                    TimestampUtc = bar.TimestampUtc,
                    Open = bar.Open,
                    High = bar.High,
                    Low = bar.Low,
                    Close = bar.Close,
                    Volume = bar.Volume
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DomainTick>> ReadTicksAsync(Symbol symbol, MarketDataSource source, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken)
    {
        await using var db = _contextFactory();
        var sourceValue = source.ToString();
        return await db.Ticks
            .AsNoTracking()
            .Where(x => x.Symbol == symbol.Value && x.Source == sourceValue && x.TimestampUtc >= startUtc && x.TimestampUtc <= endUtc)
            .OrderBy(x => x.TimestampUtc)
            .Select(x => new DomainTick(symbol, x.Bid, x.Ask, x.TimestampUtc))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task DeleteTicksAsync(Symbol symbol, MarketDataSource source, MarketDataTimeframe timeframe, IReadOnlyList<DateTime> timestampsUtc, CancellationToken cancellationToken)
    {
        if (timestampsUtc.Count == 0)
        {
            return;
        }

        await using var db = _contextFactory();
        var sourceValue = source.ToString();
        var lookup = timestampsUtc
            .Select(x => DateTime.SpecifyKind(x, DateTimeKind.Utc))
            .ToHashSet();
        var existing = await db.Ticks
            .Where(x => x.Symbol == symbol.Value && x.Source == sourceValue && lookup.Contains(x.TimestampUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        db.Ticks.RemoveRange(existing);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DomainOhlcv>> ReadDailyBarsAsync(Symbol symbol, MarketDataSource source, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken)
    {
        await using var db = _contextFactory();
        var sourceValue = source.ToString();
        return await db.DailyBars
            .AsNoTracking()
            .Where(x => x.Symbol == symbol.Value && x.Source == sourceValue && x.TimestampUtc >= startUtc && x.TimestampUtc <= endUtc)
            .OrderBy(x => x.TimestampUtc)
            .Select(x => new DomainOhlcv(symbol, x.Open, x.High, x.Low, x.Close, x.Volume, x.TimestampUtc, source == MarketDataSource.Secondary))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task DeleteDailyBarsAsync(Symbol symbol, MarketDataSource source, IReadOnlyList<DateTime> timestampsUtc, CancellationToken cancellationToken)
    {
        if (timestampsUtc.Count == 0)
        {
            return;
        }

        await using var db = _contextFactory();
        var sourceValue = source.ToString();
        var lookup = timestampsUtc
            .Select(x => DateTime.SpecifyKind(x, DateTimeKind.Utc))
            .ToHashSet();
        var existing = await db.DailyBars
            .Where(x => x.Symbol == symbol.Value && x.Source == sourceValue && lookup.Contains(x.TimestampUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        db.DailyBars.RemoveRange(existing);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DomainOhlcv>> ReadLatestDailyBarsAsync(Symbol symbol, int limit, CancellationToken cancellationToken)
    {
        var boundedLimit = Math.Max(1, limit);
        await using var db = _contextFactory();
        return await db.DailyBars
            .AsNoTracking()
            .Where(x => x.Symbol == symbol.Value)
            .OrderByDescending(x => x.TimestampUtc)
            .Take(boundedLimit)
            .Select(x => new DomainOhlcv(symbol, x.Open, x.High, x.Low, x.Close, x.Volume, x.TimestampUtc, x.Source == MarketDataSource.Secondary.ToString()))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
