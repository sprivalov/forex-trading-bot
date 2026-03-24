using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData.Entities;
using Microsoft.EntityFrameworkCore;

namespace Apex.Infrastructure.MarketData;

public sealed class EfIngestionPersistenceCoordinator : IIngestionPersistenceCoordinator
{
    private const int MaxSaveRetries = 2;
    private readonly Func<MarketDataDbContext> _contextFactory;

    public EfIngestionPersistenceCoordinator(Func<MarketDataDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public Task PersistTickBatchWithCheckpointAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainTick> ticks,
        DateTime watermarkUtc,
        CancellationToken cancellationToken)
    {
        return PersistAsync(
            symbol,
            source,
            MarketDataTimeframe.Tick,
            watermarkUtc,
            async db =>
            {
                var sourceValue = source.ToString();
                var normalized = ticks
                    .Select(x => x with { TimestampUtc = DateTime.SpecifyKind(x.TimestampUtc, DateTimeKind.Utc) })
                    .ToArray();
                if (normalized.Length == 0)
                {
                    return;
                }

                var minUtc = normalized.Min(x => x.TimestampUtc);
                var maxUtc = normalized.Max(x => x.TimestampUtc);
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
            },
            cancellationToken);
    }

    public Task PersistDailyBatchWithCheckpointAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainOhlcv> bars,
        DateTime watermarkUtc,
        CancellationToken cancellationToken)
    {
        return PersistAsync(
            symbol,
            source,
            MarketDataTimeframe.Daily,
            watermarkUtc,
            async db =>
            {
                var sourceValue = source.ToString();
                var normalized = bars
                    .Select(x => x with { TimestampUtc = DateTime.SpecifyKind(x.TimestampUtc, DateTimeKind.Utc) })
                    .ToArray();
                if (normalized.Length == 0)
                {
                    return;
                }

                var minUtc = normalized.Min(x => x.TimestampUtc);
                var maxUtc = normalized.Max(x => x.TimestampUtc);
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
            },
            cancellationToken);
    }

    private async Task PersistAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        DateTime watermarkUtc,
        Func<MarketDataDbContext, Task> writeBatch,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxSaveRetries; attempt++)
        {
            await using var db = _contextFactory();
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await writeBatch(db).ConfigureAwait(false);

            var sourceValue = source.ToString();
            var timeframeValue = timeframe.ToString();
            var normalizedWatermark = DateTime.SpecifyKind(watermarkUtc, DateTimeKind.Utc);
            var checkpoint = await db.Checkpoints
                .FirstOrDefaultAsync(
                    x => x.Symbol == symbol.Value && x.Source == sourceValue && x.Timeframe == timeframeValue,
                    cancellationToken)
                .ConfigureAwait(false);
            if (checkpoint is null)
            {
                db.Checkpoints.Add(new IngestionCheckpointEntity
                {
                    Symbol = symbol.Value,
                    Source = sourceValue,
                    Timeframe = timeframeValue,
                    WatermarkUtc = normalizedWatermark
                });
            }
            else
            {
                checkpoint.WatermarkUtc = normalizedWatermark;
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (DbUpdateException) when (attempt < MaxSaveRetries - 1)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
