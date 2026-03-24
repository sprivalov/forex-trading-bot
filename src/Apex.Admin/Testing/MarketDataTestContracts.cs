namespace Apex.Admin.Testing;

public sealed record MarketDataDatasetBuildRequest(
    string Symbol,
    DateTime InSampleStartUtc,
    DateTime InSampleEndUtc,
    DateTime OutOfSampleStartUtc,
    DateTime OutOfSampleEndUtc,
    string AdjustmentPolicyVersion,
    decimal ValidationThreshold);

public sealed record MarketDataDatasetBuildResponse(
    string Symbol,
    string AdjustmentPolicyVersion,
    string SourceProvenance,
    bool ValidationPassed,
    int AnomalyCount,
    string DatasetHash,
    IReadOnlyList<MarketDataAnomalyRow> Anomalies);

public sealed record MarketDataDukascopyIngestRequest(
    string Symbol,
    string StartUtc,
    string EndUtc,
    bool CorruptPayload = false,
    bool FailFirstAttempt = false,
    string PersistenceMode = "InMemory");

public sealed record MarketDataDukascopyIngestResponse(
    int TickCount,
    DateTime? TickWatermarkUtc,
    int DownloadAttempts);

public sealed record MarketDataAnomalyRow(
    DateTime TimestampUtc,
    string Symbol,
    string AnomalyType,
    decimal PrimaryClose,
    decimal SecondaryClose,
    decimal DivergencePercent);

public sealed record MarketDataCheckpointRow(
    string Symbol,
    string Source,
    string Timeframe,
    DateTime WatermarkUtc);

public sealed record MarketDataDailyBarRow(
    DateTime DateUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    string Source);

public sealed record MarketDataPersistenceModeResponse(string Mode);
