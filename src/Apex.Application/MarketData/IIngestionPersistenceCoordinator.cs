using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Application.MarketData;

public interface IIngestionPersistenceCoordinator
{
    Task PersistTickBatchWithCheckpointAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainTick> ticks,
        DateTime watermarkUtc,
        CancellationToken cancellationToken);

    Task PersistDailyBatchWithCheckpointAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainOhlcv> bars,
        DateTime watermarkUtc,
        CancellationToken cancellationToken);
}
