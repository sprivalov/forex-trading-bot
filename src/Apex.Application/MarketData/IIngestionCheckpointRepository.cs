using Apex.Domain.ValueObjects;

namespace Apex.Application.MarketData;

public interface IIngestionCheckpointRepository
{
    Task<DateTime?> GetWatermarkUtcAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        CancellationToken cancellationToken);

    Task SaveWatermarkUtcAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        DateTime watermarkUtc,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<IngestionCheckpointStatus>> ListWatermarksAsync(
        CancellationToken cancellationToken);
}

public readonly record struct IngestionCheckpointStatus(
    Symbol Symbol,
    MarketDataSource Source,
    MarketDataTimeframe Timeframe,
    DateTime WatermarkUtc);
