using Apex.Application.MarketData;

namespace Apex.Application.AI;

public sealed class DefaultMarketFeatureProvider : IMarketFeatureProvider
{
    public ValueTask<MarketFeatures> GetAsync(TickData tick, CancellationToken cancellationToken)
    {
        var spread = tick.Ask - tick.Bid;
        var volatility = spread * 10m;
        const string session = "Unknown";
        const decimal rsi = 50m;
        return ValueTask.FromResult(new MarketFeatures(volatility, session, rsi, spread));
    }
}
