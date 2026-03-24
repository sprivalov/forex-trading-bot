using Apex.Application.MarketData;
using Apex.Application.Strategies;
using Apex.Application.Admin;
using Apex.Admin.Hubs;
using Apex.Admin.Security;
using Apex.Admin.Services;
using Apex.Admin.Testing;
using Apex.Domain.MarketData;
using Apex.Domain.Strategies;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Apex.Application.Tests.MarketData;

public sealed class LivePriceHubMarketDataTests
{
    [Fact]
    public async Task IngestMarketData_Throws_WhenRangeExceedsServerCap()
    {
        var hub = CreateHub(CancellationToken.None);

        var ex = await Assert.ThrowsAsync<HubException>(() => hub.IngestMarketData(
            new MarketDataDukascopyIngestRequest(
                "EURUSD",
                "2026-01-01T00:00:00Z",
                "2026-03-15T00:00:00Z")));

        Assert.Contains("exceeds 31 days", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task IngestMarketData_Stops_WhenConnectionAlreadyCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var hub = CreateHub(cts.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => hub.IngestMarketData(
            new MarketDataDukascopyIngestRequest(
                "EURUSD",
                "2026-01-01T00:00:00Z",
                "2026-01-02T00:00:00Z")));
    }

    [Fact]
    public async Task BuildMarketDataDataset_Throws_WhenRangeExceedsServerCap()
    {
        var hub = CreateHub(CancellationToken.None);

        var ex = await Assert.ThrowsAsync<HubException>(() => hub.BuildMarketDataDataset(
            new MarketDataDatasetBuildRequest(
                "EURUSD",
                new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2025, 12, 31, 23, 59, 59, DateTimeKind.Utc),
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 12, 31, 23, 59, 59, DateTimeKind.Utc),
                "v1",
                0.001m)));

        Assert.Contains("Dataset window exceeds", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static LivePriceHub CreateHub(CancellationToken connectionAborted)
    {
        var symbol = new Symbol("EURUSD");
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var timeSeries = new InMemoryTimeSeriesRepository();
        var checkpoints = new InMemoryIngestionCheckpointRepository();
        var coordinator = new IngestionPersistenceCoordinator(timeSeries, checkpoints);
        var primary = new StubProvider(
            MarketDataSource.Primary,
            [new DomainTick(symbol, 1.1000m, 1.1002m, now.AddMinutes(1))],
            []);
        var secondary = new StubProvider(
            MarketDataSource.Secondary,
            [],
            [new DomainOhlcv(symbol, 1m, 2m, 1m, 1.5m, 100m, now, true)]);
        var orchestrator = new HistoricalIngestionOrchestrator(primary, secondary, coordinator, checkpoints);
        var datasetService = new DatasetAssemblyService(timeSeries);
        var validator = new MarketDataValidator();
        var marketDataFacade = new MarketDataHubFacade(
            orchestrator,
            checkpoints,
            datasetService,
            validator,
            timeSeries,
            Options.Create(new MarketDataPersistenceOptions { Mode = "InMemory" }));

        var hub = new LivePriceHub(
            strategyHubFacade: new StrategyHubFacade(new ConfigurationBuilder().AddInMemoryCollection().Build(), new NoopStrategyEvaluationService()),
            marketDataHubFacade: marketDataFacade,
            fixHubFacade: null!,
            simulatorHubFacade: null!,
            riskHubFacade: null!,
            telemetry: new AdminTelemetryService())
        {
            Context = new TestHubCallerContext(connectionAborted)
        };

        return hub;
    }

    private sealed class NoopStrategyEvaluationService : IStrategyEvaluationService
    {
        public ValueTask<StrategyEvaluationResult> EvaluateAsync(StrategyEvaluationRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(new StrategyEvaluationResult(
                SignalDirection.Neutral,
                null,
                0.5f,
                false,
                true,
                "neutral",
                "Mock",
                []));
    }

    private sealed class StubProvider : IMarketDataProvider
    {
        private readonly IReadOnlyList<DomainTick> _ticks;
        private readonly IReadOnlyList<DomainOhlcv> _bars;

        public StubProvider(MarketDataSource source, IReadOnlyList<DomainTick> ticks, IReadOnlyList<DomainOhlcv> bars)
        {
            Source = source;
            _ticks = ticks;
            _bars = bars;
        }

        public MarketDataSource Source { get; }

        public async IAsyncEnumerable<DomainTick> ReadTicksAsync(
            MarketDataWindow window,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var tick in _ticks)
            {
                if (tick.TimestampUtc >= window.StartUtc && tick.TimestampUtc <= window.EndUtc)
                {
                    yield return tick;
                }

                await Task.Yield();
            }
        }

        public async IAsyncEnumerable<DomainOhlcv> ReadDailyBarsAsync(
            MarketDataWindow window,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var bar in _bars)
            {
                if (bar.TimestampUtc >= window.StartUtc && bar.TimestampUtc <= window.EndUtc)
                {
                    yield return bar;
                }

                await Task.Yield();
            }
        }
    }

    private sealed class TestHubCallerContext(CancellationToken connectionAborted) : HubCallerContext
    {
        public override string ConnectionId => "test-connection";
        public override string? UserIdentifier => "test-user";
        public override System.Security.Claims.ClaimsPrincipal? User => null;
        public override Microsoft.AspNetCore.Http.Features.IFeatureCollection Features { get; } =
            new Microsoft.AspNetCore.Http.Features.FeatureCollection();
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override CancellationToken ConnectionAborted => connectionAborted;
        public override void Abort() { }
    }
}
