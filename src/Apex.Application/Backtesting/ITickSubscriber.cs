using Apex.Application.MarketData;

namespace Apex.Application.Backtesting;

public interface ITickSubscriber
{
    ValueTask OnTickAsync(TickData tick, CancellationToken cancellationToken);
}
