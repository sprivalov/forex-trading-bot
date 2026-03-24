using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Application.MarketData;

public interface ITimeSeriesRepository
{
    Task UpsertTicksAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainTick> ticks,
        CancellationToken cancellationToken);

    Task UpsertDailyBarsAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DomainOhlcv> bars,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DomainTick>> ReadTicksAsync(
        Symbol symbol,
        MarketDataSource source,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken);

    Task DeleteTicksAsync(
        Symbol symbol,
        MarketDataSource source,
        MarketDataTimeframe timeframe,
        IReadOnlyList<DateTime> timestampsUtc,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DomainOhlcv>> ReadDailyBarsAsync(
        Symbol symbol,
        MarketDataSource source,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken);

    Task DeleteDailyBarsAsync(
        Symbol symbol,
        MarketDataSource source,
        IReadOnlyList<DateTime> timestampsUtc,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DomainOhlcv>> ReadLatestDailyBarsAsync(
        Symbol symbol,
        int limit,
        CancellationToken cancellationToken);
}
