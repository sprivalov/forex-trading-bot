using Apex.Application.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData.Entities;
using Microsoft.EntityFrameworkCore;

namespace Apex.Infrastructure.MarketData;

public sealed class EfIngestionCheckpointRepository : IIngestionCheckpointRepository
{
    private readonly Func<MarketDataDbContext> _contextFactory;

    public EfIngestionCheckpointRepository(Func<MarketDataDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<DateTime?> GetWatermarkUtcAsync(Symbol symbol, MarketDataSource source, MarketDataTimeframe timeframe, CancellationToken cancellationToken)
    {
        await using var db = _contextFactory();
        var sourceValue = source.ToString();
        var timeframeValue = timeframe.ToString();
        var row = await db.Checkpoints
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Symbol == symbol.Value && x.Source == sourceValue && x.Timeframe == timeframeValue,
                cancellationToken)
            .ConfigureAwait(false);
        return row?.WatermarkUtc;
    }

    public async Task SaveWatermarkUtcAsync(Symbol symbol, MarketDataSource source, MarketDataTimeframe timeframe, DateTime watermarkUtc, CancellationToken cancellationToken)
    {
        await using var db = _contextFactory();
        var sourceValue = source.ToString();
        var timeframeValue = timeframe.ToString();
        var normalized = DateTime.SpecifyKind(watermarkUtc, DateTimeKind.Utc);
        var row = await db.Checkpoints
            .FirstOrDefaultAsync(
                x => x.Symbol == symbol.Value && x.Source == sourceValue && x.Timeframe == timeframeValue,
                cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            db.Checkpoints.Add(new IngestionCheckpointEntity
            {
                Symbol = symbol.Value,
                Source = sourceValue,
                Timeframe = timeframeValue,
                WatermarkUtc = normalized
            });
        }
        else
        {
            row.WatermarkUtc = normalized;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IngestionCheckpointStatus>> ListWatermarksAsync(CancellationToken cancellationToken)
    {
        await using var db = _contextFactory();
        var rows = await db.Checkpoints
            .AsNoTracking()
            .OrderBy(x => x.Symbol)
            .ThenBy(x => x.Source)
            .ThenBy(x => x.Timeframe)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(x => new IngestionCheckpointStatus(
            new Symbol(x.Symbol),
            Enum.Parse<MarketDataSource>(x.Source),
            Enum.Parse<MarketDataTimeframe>(x.Timeframe),
            DateTime.SpecifyKind(x.WatermarkUtc, DateTimeKind.Utc))).ToArray();
    }
}
