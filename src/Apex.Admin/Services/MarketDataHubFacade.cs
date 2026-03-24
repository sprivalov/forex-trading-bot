using Apex.Application.Admin;
using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.AspNetCore.SignalR;
using System.Globalization;

namespace Apex.Admin.Services;

public sealed class MarketDataHubFacade : IMarketDataHubFacade
{
    private const int MaxIngestionWindowDays = 31;
    private const int MaxDatasetWindowDays = 366;
    private readonly HistoricalIngestionOrchestrator _historicalIngestionOrchestrator;
    private readonly IIngestionCheckpointRepository _checkpointRepository;
    private readonly DatasetAssemblyService _datasetAssemblyService;
    private readonly IMarketDataValidator _marketDataValidator;
    private readonly ITimeSeriesRepository _timeSeriesRepository;
    private readonly MarketDataPersistenceOptions _marketDataPersistenceOptions;

    public MarketDataHubFacade(
        HistoricalIngestionOrchestrator historicalIngestionOrchestrator,
        IIngestionCheckpointRepository checkpointRepository,
        DatasetAssemblyService datasetAssemblyService,
        IMarketDataValidator marketDataValidator,
        ITimeSeriesRepository timeSeriesRepository,
        Microsoft.Extensions.Options.IOptions<MarketDataPersistenceOptions> marketDataPersistenceOptions)
    {
        _historicalIngestionOrchestrator = historicalIngestionOrchestrator;
        _checkpointRepository = checkpointRepository;
        _datasetAssemblyService = datasetAssemblyService;
        _marketDataValidator = marketDataValidator;
        _timeSeriesRepository = timeSeriesRepository;
        _marketDataPersistenceOptions = marketDataPersistenceOptions.Value;
    }

    public string GetPersistenceMode() => _marketDataPersistenceOptions.Mode;

    public async Task<IReadOnlyList<MarketDataCheckpointData>> GetCheckpointsAsync(CancellationToken cancellationToken)
    {
        var rows = await _checkpointRepository.ListWatermarksAsync(cancellationToken);
        return rows.Select(x => new MarketDataCheckpointData(
            x.Symbol.Value,
            x.Source.ToString(),
            x.Timeframe.ToString(),
            x.WatermarkUtc)).ToArray();
    }

    public async Task<MarketDataIngestResult> IngestAsync(MarketDataIngestInput input, CancellationToken cancellationToken)
    {
        if (!DateTime.TryParse(input.StartUtc, null, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var startUtc) ||
            !DateTime.TryParse(input.EndUtc, null, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var endUtc))
        {
            throw new HubException("Invalid StartUtc/EndUtc values.");
        }

        startUtc = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
        endUtc = DateTime.SpecifyKind(endUtc, DateTimeKind.Utc);
        if (endUtc < startUtc)
            throw new HubException("EndUtc must be greater than or equal to StartUtc.");
        if (endUtc - startUtc > TimeSpan.FromDays(MaxIngestionWindowDays))
            throw new HubException($"Ingestion window exceeds {MaxIngestionWindowDays} days.");

        var symbol = new Symbol(input.Symbol.Trim().ToUpperInvariant());
        var metrics = await _historicalIngestionOrchestrator.IngestAsync(new MarketDataWindow(symbol, startUtc, endUtc), cancellationToken);
        var checkpoint = await _checkpointRepository.GetWatermarkUtcAsync(symbol, MarketDataSource.Primary, MarketDataTimeframe.Tick, cancellationToken);
        return new MarketDataIngestResult((int)metrics.TickRecords, checkpoint, 0);
    }

    public async Task<MarketDataDatasetResult> BuildDatasetAsync(MarketDataDatasetInput input, CancellationToken cancellationToken)
    {
        var symbol = new Symbol(input.Symbol.Trim().ToUpperInvariant());
        if (input.OutOfSampleStartUtc < input.InSampleStartUtc ||
            input.OutOfSampleEndUtc < input.OutOfSampleStartUtc ||
            input.InSampleEndUtc < input.InSampleStartUtc)
            throw new HubException("Invalid dataset range boundaries.");
        if (input.OutOfSampleEndUtc - input.InSampleStartUtc > TimeSpan.FromDays(MaxDatasetWindowDays))
            throw new HubException($"Dataset window exceeds {MaxDatasetWindowDays} days.");

        var primaryBars = await _timeSeriesRepository.ReadDailyBarsAsync(symbol, MarketDataSource.Primary, input.InSampleStartUtc, input.OutOfSampleEndUtc, cancellationToken);
        var secondaryBars = await _timeSeriesRepository.ReadDailyBarsAsync(symbol, MarketDataSource.Secondary, input.InSampleStartUtc, input.OutOfSampleEndUtc, cancellationToken);
        var anomalies = new List<DataAnomalyEvent>();
        await foreach (var anomaly in _marketDataValidator.ValidateDailyCloseAsync(ToAsync(primaryBars), ToAsync(secondaryBars), input.ValidationThreshold, Guid.NewGuid().ToString("N"), cancellationToken))
            anomalies.Add(anomaly);
        var buildResult = await _datasetAssemblyService.BuildAsync(new DatasetBuildRequest(
            symbol,
            input.InSampleStartUtc,
            input.InSampleEndUtc,
            input.OutOfSampleStartUtc,
            input.OutOfSampleEndUtc,
            input.AdjustmentPolicyVersion), anomalies.Count == 0, cancellationToken);
        return new MarketDataDatasetResult(
            input.Symbol,
            input.AdjustmentPolicyVersion,
            buildResult.Manifest.SourceProvenance,
            buildResult.Manifest.SecondaryValidationPassed,
            anomalies.Count,
            buildResult.Manifest.DatasetHash,
            anomalies);
    }

    public Task<IReadOnlyList<DomainOhlcv>> GetLatestDailyBarsAsync(string symbol, int limit, CancellationToken cancellationToken)
        => _timeSeriesRepository.ReadLatestDailyBarsAsync(new Symbol(symbol.Trim().ToUpperInvariant()), Math.Clamp(limit, 1, 100), cancellationToken);

    private static async IAsyncEnumerable<DomainOhlcv> ToAsync(IReadOnlyList<DomainOhlcv> rows)
    {
        foreach (var row in rows)
        {
            yield return row;
            await Task.Yield();
        }
    }
}
