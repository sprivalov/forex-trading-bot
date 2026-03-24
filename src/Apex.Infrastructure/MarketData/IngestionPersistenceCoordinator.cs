using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.MarketData;

public sealed class IngestionPersistenceCoordinator : IIngestionPersistenceCoordinator
{
    private static readonly TimeSpan CompensationTimeout = TimeSpan.FromSeconds(5);
    private readonly ITimeSeriesRepository _timeSeriesRepository;
    private readonly IIngestionCheckpointRepository _checkpointRepository;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public IngestionPersistenceCoordinator(
        ITimeSeriesRepository timeSeriesRepository,
        IIngestionCheckpointRepository checkpointRepository)
    {
        _timeSeriesRepository = timeSeriesRepository;
        _checkpointRepository = checkpointRepository;
    }

    public async Task PersistTickBatchWithCheckpointAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainTick> ticks,
        DateTime watermarkUtc,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var tickTimestampsUtc = ticks
                .Select(x => DateTime.SpecifyKind(x.TimestampUtc, DateTimeKind.Utc))
                .Distinct()
                .OrderBy(x => x)
                .ToArray();
            var existingTicksByTimestamp = await ReadExistingTicksByTimestampAsync(
                symbol,
                source,
                tickTimestampsUtc,
                cancellationToken).ConfigureAwait(false);

            await _timeSeriesRepository.UpsertTicksAsync(symbol, source, ticks, cancellationToken).ConfigureAwait(false);
            try
            {
                await _checkpointRepository.SaveWatermarkUtcAsync(
                    symbol,
                    source,
                    MarketDataTimeframe.Tick,
                    watermarkUtc,
                    cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                using var compensationCts = new CancellationTokenSource(CompensationTimeout);
                var toRestore = new List<DomainTick>(tickTimestampsUtc.Length);
                var toDelete = new List<DateTime>(tickTimestampsUtc.Length);
                foreach (var ts in tickTimestampsUtc)
                {
                    if (existingTicksByTimestamp.TryGetValue(ts, out var existing))
                    {
                        toRestore.Add(existing);
                    }
                    else
                    {
                        toDelete.Add(ts);
                    }
                }

                if (toRestore.Count > 0)
                {
                    await _timeSeriesRepository.UpsertTicksAsync(
                        symbol,
                        source,
                        toRestore,
                        compensationCts.Token).ConfigureAwait(false);
                }

                if (toDelete.Count > 0)
                {
                    await _timeSeriesRepository.DeleteTicksAsync(
                        symbol,
                        source,
                        MarketDataTimeframe.Tick,
                        toDelete,
                        compensationCts.Token).ConfigureAwait(false);
                }
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task PersistDailyBatchWithCheckpointAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainOhlcv> bars,
        DateTime watermarkUtc,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var barTimestampsUtc = bars
                .Select(x => DateTime.SpecifyKind(x.TimestampUtc, DateTimeKind.Utc))
                .Distinct()
                .OrderBy(x => x)
                .ToArray();
            var existingBarsByTimestamp = await ReadExistingBarsByTimestampAsync(
                symbol,
                source,
                barTimestampsUtc,
                cancellationToken).ConfigureAwait(false);

            await _timeSeriesRepository.UpsertDailyBarsAsync(symbol, source, bars, cancellationToken).ConfigureAwait(false);
            try
            {
                await _checkpointRepository.SaveWatermarkUtcAsync(
                    symbol,
                    source,
                    MarketDataTimeframe.Daily,
                    watermarkUtc,
                    cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                using var compensationCts = new CancellationTokenSource(CompensationTimeout);
                var toRestore = new List<DomainOhlcv>(barTimestampsUtc.Length);
                var toDelete = new List<DateTime>(barTimestampsUtc.Length);
                foreach (var ts in barTimestampsUtc)
                {
                    if (existingBarsByTimestamp.TryGetValue(ts, out var existing))
                    {
                        toRestore.Add(existing);
                    }
                    else
                    {
                        toDelete.Add(ts);
                    }
                }

                if (toRestore.Count > 0)
                {
                    await _timeSeriesRepository.UpsertDailyBarsAsync(
                        symbol,
                        source,
                        toRestore,
                        compensationCts.Token).ConfigureAwait(false);
                }

                if (toDelete.Count > 0)
                {
                    await _timeSeriesRepository.DeleteDailyBarsAsync(
                        symbol,
                        source,
                        toDelete,
                        compensationCts.Token).ConfigureAwait(false);
                }
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<DateTime, DomainTick>> ReadExistingTicksByTimestampAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DateTime> timestampsUtc,
        CancellationToken cancellationToken)
    {
        if (timestampsUtc.Count == 0)
        {
            return new Dictionary<DateTime, DomainTick>();
        }

        var existing = await _timeSeriesRepository.ReadTicksAsync(
            symbol,
            source,
            timestampsUtc[0],
            timestampsUtc[^1],
            cancellationToken).ConfigureAwait(false);
        return existing.ToDictionary(
            x => DateTime.SpecifyKind(x.TimestampUtc, DateTimeKind.Utc),
            x => x);
    }

    private async Task<Dictionary<DateTime, DomainOhlcv>> ReadExistingBarsByTimestampAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DateTime> timestampsUtc,
        CancellationToken cancellationToken)
    {
        if (timestampsUtc.Count == 0)
        {
            return new Dictionary<DateTime, DomainOhlcv>();
        }

        var existing = await _timeSeriesRepository.ReadDailyBarsAsync(
            symbol,
            source,
            timestampsUtc[0],
            timestampsUtc[^1],
            cancellationToken).ConfigureAwait(false);
        return existing.ToDictionary(
            x => DateTime.SpecifyKind(x.TimestampUtc, DateTimeKind.Utc),
            x => x);
    }
}
