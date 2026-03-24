using Apex.Domain.MarketData;

namespace Apex.Application.MarketData;

public readonly record struct IngestionMetrics(
    long TickRecords,
    long DailyRecords,
    DateTime StartedAtUtc,
    DateTime CompletedAtUtc,
    decimal RecordsPerSecond);

public sealed class HistoricalIngestionOrchestrator
{
    private const int BatchSize = 5_000;
    private readonly IMarketDataProvider _primaryProvider;
    private readonly IMarketDataProvider _secondaryProvider;
    private readonly IIngestionPersistenceCoordinator _persistenceCoordinator;
    private readonly IIngestionCheckpointRepository _checkpointRepository;
    private readonly IIngestionObservabilitySink _observabilitySink;

    public HistoricalIngestionOrchestrator(
        IMarketDataProvider primaryProvider,
        IMarketDataProvider secondaryProvider,
        IIngestionPersistenceCoordinator persistenceCoordinator,
        IIngestionCheckpointRepository checkpointRepository,
        IIngestionObservabilitySink? observabilitySink = null)
    {
        _primaryProvider = primaryProvider;
        _secondaryProvider = secondaryProvider;
        _persistenceCoordinator = persistenceCoordinator;
        _checkpointRepository = checkpointRepository;
        _observabilitySink = observabilitySink ?? new NullIngestionObservabilitySink();
    }

    public async Task<IngestionMetrics> IngestAsync(MarketDataWindow window, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        long tickRecords = 0;
        long dailyRecords = 0;

        var tickStart = await _checkpointRepository.GetWatermarkUtcAsync(
            window.Symbol,
            MarketDataSource.Primary,
            MarketDataTimeframe.Tick,
            cancellationToken).ConfigureAwait(false) ?? window.StartUtc;

        var tickBatch = new List<DomainTick>(BatchSize);
        await foreach (var tick in _primaryProvider.ReadTicksAsync(
                           new MarketDataWindow(window.Symbol, tickStart, window.EndUtc),
                           cancellationToken).ConfigureAwait(false))
        {
            tickBatch.Add(tick);
            if (tickBatch.Count < BatchSize)
            {
                continue;
            }

            var lastTimestamp = tickBatch.Max(x => x.TimestampUtc);
            await _persistenceCoordinator.PersistTickBatchWithCheckpointAsync(
                window.Symbol,
                MarketDataSource.Primary,
                tickBatch,
                lastTimestamp,
                cancellationToken).ConfigureAwait(false);
            tickRecords += tickBatch.Count;
            tickBatch.Clear();
        }

        if (tickBatch.Count > 0)
        {
            var lastTimestamp = tickBatch.Max(x => x.TimestampUtc);
            await _persistenceCoordinator.PersistTickBatchWithCheckpointAsync(
                window.Symbol,
                MarketDataSource.Primary,
                tickBatch,
                lastTimestamp,
                cancellationToken).ConfigureAwait(false);
            tickRecords += tickBatch.Count;
        }

        var dailyStart = await _checkpointRepository.GetWatermarkUtcAsync(
            window.Symbol,
            MarketDataSource.Secondary,
            MarketDataTimeframe.Daily,
            cancellationToken).ConfigureAwait(false) ?? window.StartUtc;

        var dailyBatch = new List<DomainOhlcv>(1_000);
        await foreach (var bar in _secondaryProvider.ReadDailyBarsAsync(
                           new MarketDataWindow(window.Symbol, dailyStart, window.EndUtc),
                           cancellationToken).ConfigureAwait(false))
        {
            dailyBatch.Add(bar);
            if (dailyBatch.Count < 1_000)
            {
                continue;
            }

            var lastTimestamp = dailyBatch.Max(x => x.TimestampUtc);
            await _persistenceCoordinator.PersistDailyBatchWithCheckpointAsync(
                window.Symbol,
                MarketDataSource.Secondary,
                dailyBatch,
                lastTimestamp,
                cancellationToken).ConfigureAwait(false);
            dailyRecords += dailyBatch.Count;
            dailyBatch.Clear();
        }

        if (dailyBatch.Count > 0)
        {
            var lastTimestamp = dailyBatch.Max(x => x.TimestampUtc);
            await _persistenceCoordinator.PersistDailyBatchWithCheckpointAsync(
                window.Symbol,
                MarketDataSource.Secondary,
                dailyBatch,
                lastTimestamp,
                cancellationToken).ConfigureAwait(false);
            dailyRecords += dailyBatch.Count;
        }

        var completedAt = DateTime.UtcNow;
        var elapsedSeconds = Math.Max(0.000001, (completedAt - startedAt).TotalSeconds);
        var throughput = (tickRecords + dailyRecords) / (decimal)elapsedSeconds;
        var metrics = new IngestionMetrics(tickRecords, dailyRecords, startedAt, completedAt, throughput);
        try
        {
            await _observabilitySink.RecordAsync(metrics, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Ingestion completion should not fail if observability sink is unavailable.
        }

        return metrics;
    }
}
