using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Apex.Admin.Security;
using Apex.Admin.Services;
using Apex.Application.Admin;
using Apex.Application.MarketData;
using Apex.Application.Risk;
using Apex.Application.Strategies;
using Apex.Contracts.Configuration;
using Apex.Domain.MarketData;
using Apex.Domain.Risk;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.Backtesting;
using Apex.Infrastructure.MarketData;
using Apex.Infrastructure.Risk;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Testing;

public static class AdminTestEndpointsDataSeedExtensions
{
    public static WebApplication MapAdminDataSeedTestEndpoints(this WebApplication app)
    {
        var testApi = app.MapGroup("/test").RequireAuthorization();
        testApi.AddEndpointFilter(async (context, next) =>
        {
            var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<AdminSecurityOptions>>().Value;
            if (!context.HttpContext.Request.Headers.TryGetValue(AdminApiKeyAuthenticationHandler.HeaderName, out var headerValue))
            {
                return Results.Unauthorized();
            }

            var providedBytes = Encoding.UTF8.GetBytes(headerValue.ToString());
            var expectedBytes = Encoding.UTF8.GetBytes(options.ApiKey);
            if (providedBytes.Length != expectedBytes.Length ||
                !CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
            {
                return Results.Unauthorized();
            }

            return await next(context);
        });
        MapMarketDataEndpoints(testApi);
        MapAdminTradeEventEndpoint(testApi);
        MapSeedEndpoint(testApi);
        return app;
    }

    private static void MapMarketDataEndpoints(RouteGroupBuilder testApi)
    {
        testApi.MapPost("/market-data/dataset-build", async (MarketDataDatasetBuildRequest request, CancellationToken cancellationToken) =>
        {
            var symbol = new Symbol(request.Symbol);
            var repository = new InMemoryTimeSeriesRepository();
            var validator = new MarketDataValidator();
            var datasetService = new DatasetAssemblyService(repository);
            var dukascopyBars = new[] { new DomainOhlcv(symbol, 100m, 105m, 95m, 102.0m, 1000m, request.InSampleStartUtc, false), new DomainOhlcv(symbol, 102m, 106m, 96m, 103.0m, 1100m, request.OutOfSampleStartUtc, false) };
            var tiingoBars = new[] { new DomainOhlcv(symbol, 99m, 104m, 94m, 101.9m, 900m, request.InSampleStartUtc, true), new DomainOhlcv(symbol, 101m, 105m, 95m, 103.5m, 1200m, request.OutOfSampleStartUtc, true) };
            await repository.UpsertDailyBarsAsync(symbol, MarketDataSource.Primary, dukascopyBars, cancellationToken);
            await repository.UpsertDailyBarsAsync(symbol, MarketDataSource.Secondary, tiingoBars, cancellationToken);
            var anomalies = new List<DataAnomalyEvent>();
            await foreach (var anomaly in validator.ValidateDailyCloseAsync(AdminAsyncEnumerableHelpers.ToAsync(dukascopyBars), AdminAsyncEnumerableHelpers.ToAsync(tiingoBars), request.ValidationThreshold, Guid.NewGuid().ToString("N"), cancellationToken))
            {
                anomalies.Add(anomaly);
            }

            var buildResult = await datasetService.BuildAsync(new DatasetBuildRequest(symbol, request.InSampleStartUtc, request.InSampleEndUtc, request.OutOfSampleStartUtc, request.OutOfSampleEndUtc, request.AdjustmentPolicyVersion), anomalies.Count == 0, cancellationToken);
            return Results.Ok(new MarketDataDatasetBuildResponse(request.Symbol, request.AdjustmentPolicyVersion, buildResult.Manifest.SourceProvenance, buildResult.Manifest.SecondaryValidationPassed, anomalies.Count, buildResult.Manifest.DatasetHash, anomalies.Select(x =>
            {
                var baseline = x.PrimaryClose == 0m ? 1m : x.PrimaryClose;
                var divergencePercent = decimal.Round((x.Delta / baseline) * 100m, 6);
                return new MarketDataAnomalyRow(x.DateUtc.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), x.Symbol.Value, "DailyCloseDivergence", x.PrimaryClose, x.SecondaryClose, divergencePercent);
            }).ToArray()));
        });

        testApi.MapPost("/market-data/ingest-dukascopy", async (MarketDataDukascopyIngestRequest request, CancellationToken cancellationToken) =>
        {
            if (!DateTime.TryParse(request.StartUtc, null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var startUtc) ||
                !DateTime.TryParse(request.EndUtc, null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var endUtc))
            {
                return Results.BadRequest("Invalid StartUtc/EndUtc values.");
            }

            startUtc = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
            endUtc = DateTime.SpecifyKind(endUtc, DateTimeKind.Utc);
            var symbol = new Symbol(request.Symbol);
            using var handler = new ContractMockDukascopyHandler(DukascopyContractPayloadBuilder.BuildCompressedDukascopyCsv(startUtc, endUtc, request.CorruptPayload), request.FailFirstAttempt);
            using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://mock-dukascopy.local") };
            var dukascopyClient = new DukascopyHistoricalHttpClient(httpClient, new DukascopyHistoricalClientOptions { BaseUrl = "https://mock-dukascopy.local", TickPath = "/history/ticks", MaxRetries = 2, InitialBackoffMs = 5, RequestTimeoutMs = 1000, VerifyChecksum = true }, NullLogger<DukascopyHistoricalHttpClient>.Instance);
            var orchestrator = new HistoricalIngestionOrchestrator(
                new DukascopyDataAdapter(dukascopyClient, new DukascopyPayloadDecoder(), NullLogger<DukascopyDataAdapter>.Instance),
                new StaticTiingoTestProvider(symbol, startUtc),
                new IngestionPersistenceCoordinator(new InMemoryTimeSeriesRepository(), new InMemoryIngestionCheckpointRepository()),
                new InMemoryIngestionCheckpointRepository());
            var metrics = await orchestrator.IngestAsync(new MarketDataWindow(symbol, startUtc, endUtc), cancellationToken);
            return Results.Ok(new MarketDataDukascopyIngestResponse((int)metrics.TickRecords, endUtc, handler.Attempts));
        });
    }

    private static void MapAdminTradeEventEndpoint(RouteGroupBuilder testApi)
    {
        testApi.MapPost("/admin/trade-event", async (TradeEventRequest request, AdminTelemetryService telemetryService, IHubContext<Apex.Admin.Hubs.LivePriceHub> hubContext, CancellationToken cancellationToken) =>
        {
            TradeTelemetryUpdate? sentUpdate = null;
            await telemetryService.ExecuteBroadcastFlowAsync(request.PnlDelta, request.Open, request.High, request.Low, request.Close, request.AiTriggered, request.TechnicalTriggered, request.TradeEventUtc, async (update, ct) =>
            {
                await hubContext.Clients.All.SendAsync("TradeTelemetryUpdated", update, ct);
                sentUpdate = update;
            }, cancellationToken);
            return Results.Ok(new { sentUpdate!.Pnl, sentUpdate.DisplayedAtUtc, latencyMs = (sentUpdate.DisplayedAtUtc - sentUpdate.TradeEventUtc).TotalMilliseconds, p95LatencyMs = telemetryService.P95LatencyMs() });
        });
    }

    private static void MapSeedEndpoint(RouteGroupBuilder testApi)
    {
        testApi.MapPost("/admin/seed-demo", async (
            IRiskStateRepository riskRepository,
            IOptions<AdminSecurityOptions> securityOptions,
            ISender sender,
            ITimeSeriesRepository timeSeriesRepository,
            ISimulatorRunOrchestrator simulatorRunOrchestrator,
            DemoSeedCoordinator demoSeedCoordinator,
            CancellationToken cancellationToken) =>
        {
            var scopeKey = securityOptions.Value.DefaultScopeKey;
            var seed = await demoSeedCoordinator.ExecuteAsync(scopeKey, async (state, ct) =>
            {
                var simulatorResult = await simulatorRunOrchestrator.RunAsync(
                    new SimulatorRunRequest(1000, 0.0012m, 0.0010m, 1.5m, false), ct);
                if (simulatorResult.ProcessedTicks <= 0 || string.IsNullOrWhiteSpace(simulatorResult.OutputHash))
                    throw new InvalidOperationException("Simulator seed verification failed.");

                var now = DateTime.UtcNow;
                var snapshot = await riskRepository.GetAsync(scopeKey, ct)
                    ?? DemoSeedDataBuilder.BuildActiveRiskSnapshot(scopeKey, now);

                var transitionsSeeded = await SeedRiskTransitionsAsync(
                    riskRepository, scopeKey, snapshot, now, ct);

                var symbol = new Symbol("EURUSD");
                var primaryBars = DemoSeedDataBuilder.BuildPrimaryBars(symbol, 60);
                var secondaryBars = DemoSeedDataBuilder.BuildSecondaryBars(symbol, 60);
                await timeSeriesRepository.UpsertDailyBarsAsync(symbol, MarketDataSource.Primary, primaryBars, ct);
                await timeSeriesRepository.UpsertDailyBarsAsync(symbol, MarketDataSource.Secondary, secondaryBars, ct);
                var totalBars = primaryBars.Count + secondaryBars.Count;

                var auditCount = 0;
                foreach (var (reason, actor) in new[] {
                    ("demo-seed-init", "demo_seed"),
                    ("daily-drawdown-trigger", "sentinel"),
                    ("manual-recovery", "operator") })
                {
                    var r = await sender.Send(new CancelAllAndShutdownCommand(
                        scopeKey, reason, actor, Guid.NewGuid().ToString("N"), now.AddMinutes(-10 + auditCount)), ct);
                    if (r.AuditPersisted) auditCount++;
                }

                return new DemoSeedResult(true, scopeKey, transitionsSeeded, auditCount > 0,
                    totalBars, simulatorResult.ProcessedTicks, simulatorResult.OutputHash);
            }, cancellationToken);
            return seed.Completed ? Results.Ok(seed) : Results.Conflict(seed);
        });
    }

    private static async Task<int> SeedRiskTransitionsAsync(
        IRiskStateRepository riskRepository, string scopeKey,
        RiskStateSnapshot snapshot, DateTime now, CancellationToken ct)
    {
        var plan = DemoSeedDataBuilder.BuildTransitionPlan();
        var current = snapshot;
        var count = 0;
        foreach (var (from, to, reason, offset) in plan)
        {
            var next = current with
            {
                SystemState = to,
                LockReason = to == RiskSystemState.Locked ? reason : null,
                Version = current.Version + 1,
                UpdatedAtUtc = now + offset
            };
            var evt = new RiskStateTransitionEvent(
                Guid.NewGuid().ToString("N"), scopeKey, from, to, reason,
                RiskTransitionHashBuilder.Compute(next, reason), now + offset);
            var moved = await riskRepository.TryTransitionAsync(
                scopeKey, current.Version, new RiskStateTransitionCommand(next, evt), ct);
            if (moved) { current = next; count++; }
        }
        return count;
    }
}

internal static class AdminRiskRepositoryFactory
{
    public static RedisRiskStateRepository Create(IConfiguration configuration)
    {
        var options = configuration.GetSection("Redis").Get<RedisOptions>() ?? new RedisOptions();
        return new RedisRiskStateRepository(new RedisRiskStateRepositoryOptions(options.Host, options.Port, options.ConnectTimeoutMs, options.UseTls, options.AllowInvalidServerCertificate, options.Username, options.Password));
    }
}

file static class AdminAsyncEnumerableHelpers
{
    public static async IAsyncEnumerable<T> ToAsync<T>(IEnumerable<T> items)
    {
        foreach (var item in items)
        {
            yield return item;
            await Task.Yield();
        }
    }
}

file sealed class ContractMockDukascopyHandler(byte[] payload, bool failFirstAttempt) : HttpMessageHandler
{
    private readonly byte[] _payload = payload;
    private readonly bool _failFirstAttempt = failFirstAttempt;
    public int Attempts { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Attempts++;
        if (_failFirstAttempt && Attempts == 1)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }

        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_payload) };
        response.Headers.Add("X-Content-Sha256", Convert.ToHexString(SHA256.HashData(_payload)));
        return Task.FromResult(response);
    }
}

file sealed class StaticTiingoTestProvider(Symbol symbol, DateTime startUtc) : IMarketDataProvider
{
    private readonly DomainOhlcv _bar = new(symbol, 1m, 2m, 1m, 2m, 100m, startUtc, true);
    public MarketDataSource Source => MarketDataSource.Secondary;
    public IAsyncEnumerable<DomainTick> ReadTicksAsync(MarketDataWindow window, CancellationToken cancellationToken) => AsyncEnumerable.Empty<DomainTick>();
    public async IAsyncEnumerable<DomainOhlcv> ReadDailyBarsAsync(MarketDataWindow window, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (_bar.TimestampUtc >= window.StartUtc && _bar.TimestampUtc <= window.EndUtc)
        {
            yield return _bar;
        }

        await Task.Yield();
    }
}

file static class DukascopyContractPayloadBuilder
{
    public static byte[] BuildCompressedDukascopyCsv(DateTime startUtc, DateTime endUtc, bool corruptPayload)
    {
        if (corruptPayload)
        {
            return Encoding.UTF8.GetBytes("not-a-gzip-payload");
        }

        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.SmallestSize, leaveOpen: true))
        using (var writer = new StreamWriter(gzip, Encoding.UTF8))
        {
            var current = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc).AddMinutes(1);
            var price = 1.1000m;
            while (current <= endUtc)
            {
                writer.WriteLine($"{new DateTimeOffset(current).ToUnixTimeMilliseconds()},{price:F5},{price + 0.0002m:F5}");
                current = current.AddMinutes(1);
                price += 0.0001m;
            }
        }

        return stream.ToArray();
    }
}
