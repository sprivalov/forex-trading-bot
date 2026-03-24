using Apex.Application.MarketData;
using Apex.Admin.Services;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.Services;

public sealed class BroadcastOhlcHelperTests
{
    [Fact]
    public void Next_WithVariedTicks_ProducesNonZeroPnlDeltaForAtLeastOne()
    {
        var rng = new Random(42);
        var prevClose = BroadcastOhlcHelper.InitialClose;
        var hasNonZeroPnl = false;
        for (var i = 0; i < 20; i++)
        {
            var bid = prevClose + (decimal)((rng.NextDouble() - 0.5) * 0.001);
            var ask = bid + 0.00010m;
            var tick = new TickData(new Symbol("EURUSD"), bid, ask, DateTime.UtcNow);
            var (_, _, _, _, pnlDelta, _, _) = BroadcastOhlcHelper.Next(prevClose, tick, new Random(42 + i));
            if (pnlDelta != 0) hasNonZeroPnl = true;
            prevClose = bid;
        }
        Assert.True(hasNonZeroPnl, "Expected at least one non-zero pnlDelta");
    }

    [Fact]
    public void Next_WithUpThenDownTicks_ProducesBothBullishAndBearishCandles()
    {
        var rng = new Random(42);
        var prevClose = BroadcastOhlcHelper.InitialClose;
        var hasBullish = false;
        var hasBearish = false;
        var ticks = new[]
        {
            (1.10050m, 1.10060m),
            (1.10100m, 1.10110m),
            (1.10050m, 1.10060m),
            (1.10000m, 1.10010m)
        };
        foreach (var (bid, ask) in ticks)
        {
            var tick = new TickData(new Symbol("EURUSD"), bid, ask, DateTime.UtcNow);
            var (open, _, _, close, _, _, _) = BroadcastOhlcHelper.Next(prevClose, tick, rng);
            if (close > open) hasBullish = true;
            if (close < open) hasBearish = true;
            prevClose = close;
        }
        Assert.True(hasBullish && hasBearish, "Expected both bullish and bearish candles");
    }

    [Fact]
    public void Next_WithSeed42_AiTriggeredTrueForApproximately10To15PercentOf100Candles()
    {
        var rng = new Random(42);
        var prevClose = BroadcastOhlcHelper.InitialClose;
        var aiTriggeredCount = 0;
        for (var i = 0; i < 100; i++)
        {
            var bid = prevClose + (decimal)((rng.NextDouble() - 0.5) * 0.0003);
            var ask = bid + 0.00010m;
            var tick = new TickData(new Symbol("EURUSD"), bid, ask, DateTime.UtcNow);
            var (_, _, _, close, _, aiTriggered, _) = BroadcastOhlcHelper.Next(prevClose, tick, rng);
            if (aiTriggered) aiTriggeredCount++;
            prevClose = close;
        }
        var pct = aiTriggeredCount / 100.0;
        Assert.InRange(pct, 0.07, 0.20);
    }

    [Fact]
    public void Next_WithInvalidTickBidGreaterThanAsk_ReturnsIdentityCandleAndZeroPnl()
    {
        var tick = new TickData(new Symbol("EURUSD"), 1.10010m, 1.10000m, DateTime.UtcNow);
        var prevClose = 1.10005m;
        var (open, high, low, close, pnlDelta, aiTriggered, technicalTriggered) =
            BroadcastOhlcHelper.Next(prevClose, tick, new Random(42));
        Assert.Equal(prevClose, open);
        Assert.Equal(prevClose, high);
        Assert.Equal(prevClose, low);
        Assert.Equal(prevClose, close);
        Assert.Equal(0m, pnlDelta);
        Assert.False(aiTriggered);
        Assert.False(technicalTriggered);
    }
}
