using Apex.Application.MarketData;

namespace Apex.Application.Backtesting;

public interface IPriceProvider
{
    IAsyncEnumerable<TickData> ReadTicksAsync(CancellationToken cancellationToken);
}
