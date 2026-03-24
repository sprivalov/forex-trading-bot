using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.MarketData;

public sealed partial class HistoricalIngestionOrchestratorTests
{
    private sealed class StubProvider : IMarketDataProvider
    {
        private readonly IReadOnlyList<DomainTick> _ticks;
        private readonly IReadOnlyList<DomainOhlcv> _bars;

        public StubProvider(IReadOnlyList<DomainTick> ticks, IReadOnlyList<DomainOhlcv> bars)
        {
            _ticks = ticks;
            _bars = bars;
        }

        public MarketDataSource Source => MarketDataSource.Primary;

        public async IAsyncEnumerable<DomainTick> ReadTicksAsync(
            MarketDataWindow window,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var item in _ticks)
            {
                if (item.TimestampUtc >= window.StartUtc && item.TimestampUtc <= window.EndUtc)
                {
                    yield return item;
                }

                await Task.Yield();
            }
        }

        public async IAsyncEnumerable<DomainOhlcv> ReadDailyBarsAsync(
            MarketDataWindow window,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var item in _bars)
            {
                if (item.TimestampUtc >= window.StartUtc && item.TimestampUtc <= window.EndUtc)
                {
                    yield return item;
                }

                await Task.Yield();
            }
        }
    }

    private sealed class SpyPersistenceCoordinator : IIngestionPersistenceCoordinator
    {
        public int TickBatchPersistCalls { get; private set; }
        public DateTime? LastTickWatermarkUtc { get; private set; }

        public Task PersistTickBatchWithCheckpointAsync(
            Symbol symbol,
            MarketDataSource source,
            IReadOnlyList<DomainTick> ticks,
            DateTime watermarkUtc,
            CancellationToken cancellationToken)
        {
            TickBatchPersistCalls++;
            LastTickWatermarkUtc = watermarkUtc;
            return Task.CompletedTask;
        }

        public Task PersistDailyBatchWithCheckpointAsync(
            Symbol symbol,
            MarketDataSource source,
            IReadOnlyList<DomainOhlcv> bars,
            DateTime watermarkUtc,
            CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class ThrowingCheckpointRepository : IIngestionCheckpointRepository
    {
        public Task<DateTime?> GetWatermarkUtcAsync(
            Symbol symbol,
            MarketDataSource source,
            MarketDataTimeframe timeframe,
            CancellationToken cancellationToken)
            => Task.FromResult<DateTime?>(null);

        public Task SaveWatermarkUtcAsync(
            Symbol symbol,
            MarketDataSource source,
            MarketDataTimeframe timeframe,
            DateTime watermarkUtc,
            CancellationToken cancellationToken)
            => throw new InvalidOperationException("checkpoint store failed");

        public Task<IReadOnlyList<IngestionCheckpointStatus>> ListWatermarksAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<IngestionCheckpointStatus>>([]);
    }

    private sealed class CancelingThenThrowingCheckpointRepository : IIngestionCheckpointRepository
    {
        private readonly CancellationTokenSource _source;

        public CancelingThenThrowingCheckpointRepository(CancellationTokenSource source)
        {
            _source = source;
        }

        public Task<DateTime?> GetWatermarkUtcAsync(
            Symbol symbol,
            MarketDataSource source,
            MarketDataTimeframe timeframe,
            CancellationToken cancellationToken)
            => Task.FromResult<DateTime?>(null);

        public Task SaveWatermarkUtcAsync(
            Symbol symbol,
            MarketDataSource source,
            MarketDataTimeframe timeframe,
            DateTime watermarkUtc,
            CancellationToken cancellationToken)
        {
            _source.Cancel();
            throw new InvalidOperationException("checkpoint store failed");
        }

        public Task<IReadOnlyList<IngestionCheckpointStatus>> ListWatermarksAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<IngestionCheckpointStatus>>([]);
    }

    private sealed class ThrowingObservabilitySink : IIngestionObservabilitySink
    {
        public ValueTask RecordAsync(IngestionMetrics metrics, CancellationToken cancellationToken)
            => ValueTask.FromException(new InvalidOperationException("telemetry failure"));

        public ValueTask<IngestionSloSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult(new IngestionSloSnapshot(0m, 0m, 0m, 0m, DateTime.UtcNow));
    }
}
