using Apex.Application.MarketData;
using Apex.Application.Strategies;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.Strategies;

namespace Apex.Infrastructure.Tests.Strategies;

public sealed class TradyIndicatorEngineTests
{
    [Fact]
    public void EvaluateTrend_ReturnsInsufficientHistory_BeforeWarmup()
    {
        var engine = new TradyIndicatorEngine(new StrategyImplementationOptions { WarmupBars = 200 });
        var context = BuildContext(1.1000m, 1.1002m);

        var result = engine.EvaluateTrend(context);

        Assert.False(result.HasSufficientHistory);
    }

    [Fact]
    public void EvaluateTrend_ReturnsIndicators_AfterWarmup()
    {
        var engine = new TradyIndicatorEngine(new StrategyImplementationOptions { WarmupBars = 200 });
        for (var i = 0; i < 240; i++)
        {
            var price = 1.1000m + (i * 0.00001m);
            _ = engine.EvaluateTrend(BuildContext(price, price + 0.0001m));
        }

        var result = engine.EvaluateTrend(BuildContext(1.1025m, 1.1026m));

        Assert.True(result.HasSufficientHistory);
        Assert.True(result.EmaFast > 0m);
        Assert.True(result.EmaMid > 0m);
        Assert.True(result.EmaSlow > 0m);
    }

    private static StrategyContext BuildContext(decimal bid, decimal ask)
        => new(
            new TickData(new Symbol("EURUSD"), bid, ask, DateTime.UtcNow),
            0m,
            0m,
            0m,
            0m,
            0m,
            0m,
            0m,
            0m);
}
