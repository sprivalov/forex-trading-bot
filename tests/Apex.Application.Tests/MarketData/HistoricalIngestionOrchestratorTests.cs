using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;

namespace Apex.Application.Tests.MarketData;

public sealed partial class HistoricalIngestionOrchestratorTests
{
    [Fact]
    public async Task IngestAsync_ReplayDoesNotDuplicatePersistedTicks()
    {
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 3, 20, 23, 59, 59, DateTimeKind.Utc);
        var primaryProvider = new StubProvider(
            [
                new DomainTick(symbol, 1.1m, 1.1002m, start.AddMinutes(1)),
                new DomainTick(symbol, 1.101m, 1.1012m, start.AddMinutes(2))
            ],
            [
                new DomainOhlcv(symbol, 1.1m, 1.2m, 1.0m, 1.15m, 100m, start, false)
            ]);
        var secondaryProvider = new StubProvider(
            [],
            [
                new DomainOhlcv(symbol, 1.09m, 1.19m, 0.99m, 1.14m, 120m, start, true)
            ]);

        var repository = new InMemoryTimeSeriesRepository();
        var checkpoints = new InMemoryIngestionCheckpointRepository();
        var persistence = new IngestionPersistenceCoordinator(repository, checkpoints);
        var orchestrator = new HistoricalIngestionOrchestrator(primaryProvider, secondaryProvider, persistence, checkpoints);
        var window = new MarketDataWindow(symbol, start, end);

        await orchestrator.IngestAsync(window, CancellationToken.None);
        await orchestrator.IngestAsync(window, CancellationToken.None);

        var stored = await repository.ReadTicksAsync(symbol, MarketDataSource.Primary, start, end, CancellationToken.None);
        Assert.Equal(2, stored.Count);
    }

    [Fact]
    public async Task IngestAsync_RecordsThroughputMetric()
    {
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        var provider = new StubProvider(
            [new DomainTick(symbol, 1.1m, 1.1002m, start.AddMinutes(1))],
            [new DomainOhlcv(symbol, 1.1m, 1.2m, 1.0m, 1.15m, 100m, start, true)]);
        var repository = new InMemoryTimeSeriesRepository();
        var checkpoints = new InMemoryIngestionCheckpointRepository();
        var persistence = new IngestionPersistenceCoordinator(repository, checkpoints);
        var orchestrator = new HistoricalIngestionOrchestrator(provider, provider, persistence, checkpoints);

        var metrics = await orchestrator.IngestAsync(
            new MarketDataWindow(symbol, start, start.AddDays(1)),
            CancellationToken.None);

        Assert.True(metrics.RecordsPerSecond > 0m);
    }

    [Fact]
    public async Task IngestAsync_PersistsTickBatchThroughAtomicCoordinator()
    {
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        var provider = new StubProvider(
            [new DomainTick(symbol, 1.1m, 1.1002m, start.AddMinutes(1))],
            []);
        var checkpoints = new InMemoryIngestionCheckpointRepository();
        var persistence = new SpyPersistenceCoordinator();
        var orchestrator = new HistoricalIngestionOrchestrator(provider, provider, persistence, checkpoints);

        await orchestrator.IngestAsync(new MarketDataWindow(symbol, start, start.AddDays(1)), CancellationToken.None);

        Assert.Equal(1, persistence.TickBatchPersistCalls);
    }

    [Fact]
    public async Task IngestAsync_UsesMonotonicTickWatermark_WhenBatchOrderIsNotSorted()
    {
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        var late = start.AddMinutes(5);
        var early = start.AddMinutes(1);
        var provider = new StubProvider(
            [
                new DomainTick(symbol, 1.2m, 1.2002m, late),
                new DomainTick(symbol, 1.1m, 1.1002m, early)
            ],
            []);
        var checkpoints = new InMemoryIngestionCheckpointRepository();
        var persistence = new SpyPersistenceCoordinator();
        var orchestrator = new HistoricalIngestionOrchestrator(provider, provider, persistence, checkpoints);

        await orchestrator.IngestAsync(new MarketDataWindow(symbol, start, start.AddDays(1)), CancellationToken.None);

        Assert.Equal(late, persistence.LastTickWatermarkUtc);
    }

    [Fact]
    public async Task IngestAsync_DoesNotFail_WhenObservabilitySinkThrows()
    {
        var symbol = new Symbol("EURUSD");
        var start = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        var provider = new StubProvider(
            [new DomainTick(symbol, 1.1m, 1.1002m, start.AddMinutes(1))],
            []);
        var checkpoints = new InMemoryIngestionCheckpointRepository();
        var persistence = new SpyPersistenceCoordinator();
        var orchestrator = new HistoricalIngestionOrchestrator(
            provider,
            provider,
            persistence,
            checkpoints,
            new ThrowingObservabilitySink());

        var metrics = await orchestrator.IngestAsync(
            new MarketDataWindow(symbol, start, start.AddDays(1)),
            CancellationToken.None);

        Assert.Equal(1, metrics.TickRecords);
    }

    [Fact]
    public async Task PersistTickBatchWithCheckpointAsync_RollsBackBatch_WhenCheckpointSaveFails()
    {
        var symbol = new Symbol("EURUSD");
        var ts = new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc);
        var repository = new InMemoryTimeSeriesRepository();
        var coordinator = new IngestionPersistenceCoordinator(repository, new ThrowingCheckpointRepository());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.PersistTickBatchWithCheckpointAsync(
                symbol,
                MarketDataSource.Primary,
                [new DomainTick(symbol, 1.1m, 1.1002m, ts)],
                ts,
                CancellationToken.None));

        var stored = await repository.ReadTicksAsync(symbol, MarketDataSource.Primary, ts.AddMinutes(-1), ts.AddMinutes(1), CancellationToken.None);
        Assert.Empty(stored);
    }

    [Fact]
    public async Task PersistTickBatchWithCheckpointAsync_PreservesPreExistingRecord_WhenCheckpointSaveFails()
    {
        var symbol = new Symbol("EURUSD");
        var ts = new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc);
        var repository = new InMemoryTimeSeriesRepository();
        await repository.UpsertTicksAsync(
            symbol,
            MarketDataSource.Primary,
            [new DomainTick(symbol, 1.3000m, 1.3002m, ts)],
            CancellationToken.None);
        var coordinator = new IngestionPersistenceCoordinator(repository, new ThrowingCheckpointRepository());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.PersistTickBatchWithCheckpointAsync(
                symbol,
                MarketDataSource.Primary,
                [new DomainTick(symbol, 1.1000m, 1.1002m, ts)],
                ts,
                CancellationToken.None));

        var stored = await repository.ReadTicksAsync(
            symbol,
            MarketDataSource.Primary,
            ts.AddMinutes(-1),
            ts.AddMinutes(1),
            CancellationToken.None);
        Assert.Single(stored);
        Assert.Equal(1.3000m, stored[0].Bid);
    }

    [Fact]
    public async Task PersistTickBatchWithCheckpointAsync_Compensates_WhenCallerTokenCanceled()
    {
        var symbol = new Symbol("EURUSD");
        var ts = new DateTime(2026, 3, 20, 1, 0, 0, DateTimeKind.Utc);
        var repository = new InMemoryTimeSeriesRepository();
        await repository.UpsertTicksAsync(
            symbol,
            MarketDataSource.Primary,
            [new DomainTick(symbol, 1.3000m, 1.3002m, ts)],
            CancellationToken.None);
        using var canceledCts = new CancellationTokenSource();
        var coordinator = new IngestionPersistenceCoordinator(repository, new CancelingThenThrowingCheckpointRepository(canceledCts));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.PersistTickBatchWithCheckpointAsync(
                symbol,
                MarketDataSource.Primary,
                [new DomainTick(symbol, 1.1000m, 1.1002m, ts)],
                ts,
                canceledCts.Token));

        var stored = await repository.ReadTicksAsync(
            symbol,
            MarketDataSource.Primary,
            ts.AddMinutes(-1),
            ts.AddMinutes(1),
            CancellationToken.None);
        Assert.Single(stored);
        Assert.Equal(1.3000m, stored[0].Bid);
    }

}
