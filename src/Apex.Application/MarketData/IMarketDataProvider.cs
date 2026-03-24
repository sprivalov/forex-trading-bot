using Apex.Domain.MarketData;

namespace Apex.Application.MarketData;

public interface IMarketDataProvider
{
    MarketDataSource Source { get; }

    IAsyncEnumerable<DomainTick> ReadTicksAsync(MarketDataWindow window, CancellationToken cancellationToken);

    IAsyncEnumerable<DomainOhlcv> ReadDailyBarsAsync(MarketDataWindow window, CancellationToken cancellationToken);
}
