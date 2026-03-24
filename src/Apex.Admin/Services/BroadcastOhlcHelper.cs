using Apex.Application.MarketData;

namespace Apex.Admin.Services;

/// <summary>
/// OHLC derivation for live price broadcast. Testable in isolation.
/// </summary>
public static class BroadcastOhlcHelper
{
    public const decimal InitialClose = 1.10000m;

    public static (decimal Open, decimal High, decimal Low, decimal Close, decimal PnlDelta, bool AiTriggered, bool TechnicalTriggered) Next(
        decimal previousClose,
        TickData tick,
        Random rng)
    {
        if (tick.Bid > tick.Ask)
            return (previousClose, previousClose, previousClose, previousClose, 0m, false, false);

        var open = previousClose;
        var high = Math.Max(open, tick.Ask);
        var low = Math.Min(open, tick.Bid);
        var close = tick.Bid;
        var pnlDelta = (close - previousClose) * 10_000m;
        return (open, high, low, close, pnlDelta, rng.NextDouble() < 0.12, rng.NextDouble() < 0.30);
    }
}
