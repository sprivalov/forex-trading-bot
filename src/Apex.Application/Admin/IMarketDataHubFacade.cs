using Apex.Domain.MarketData;

namespace Apex.Application.Admin;

public interface IMarketDataHubFacade
{
    string GetPersistenceMode();
    Task<IReadOnlyList<MarketDataCheckpointData>> GetCheckpointsAsync(CancellationToken cancellationToken);
    Task<MarketDataIngestResult> IngestAsync(MarketDataIngestInput input, CancellationToken cancellationToken);
    Task<MarketDataDatasetResult> BuildDatasetAsync(MarketDataDatasetInput input, CancellationToken cancellationToken);
    Task<IReadOnlyList<DomainOhlcv>> GetLatestDailyBarsAsync(string symbol, int limit, CancellationToken cancellationToken);
}

public sealed record MarketDataCheckpointData(string Symbol, string Source, string Timeframe, DateTime WatermarkUtc);
public sealed record MarketDataIngestInput(string Symbol, string StartUtc, string EndUtc);
public sealed record MarketDataIngestResult(int TickRecords, DateTime? CheckpointUtc, int DownloadAttempts);
public sealed record MarketDataDatasetInput(
    string Symbol,
    DateTime InSampleStartUtc,
    DateTime InSampleEndUtc,
    DateTime OutOfSampleStartUtc,
    DateTime OutOfSampleEndUtc,
    string AdjustmentPolicyVersion,
    decimal ValidationThreshold);
public sealed record MarketDataDatasetResult(
    string Symbol,
    string AdjustmentPolicyVersion,
    string SourceProvenance,
    bool SecondaryValidationPassed,
    int AnomalyCount,
    string DatasetHash,
    IReadOnlyList<DataAnomalyEvent> Anomalies);
