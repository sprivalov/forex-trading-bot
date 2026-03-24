using Apex.Application.MarketData;
using Apex.Application.Strategies;
using Apex.Domain.Strategies;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.Strategies;

public sealed class StrategyModulesTests
{
    [Fact]
    public async Task TrendModule_EmitsBuy_WhenEmaBullishStack()
    {
        var module = new TrendStrategyModule();
        var context = BuildContext(ema20: 1.3m, ema50: 1.2m, ema200: 1.1m);

        var signal = await module.EvaluateAsync(context, CancellationToken.None);

        Assert.Equal(SignalDirection.Buy, signal.Direction);
    }

    [Fact]
    public async Task SwingModule_EmitsSell_WhenAtResistanceAndLowFib()
    {
        var module = new SwingStrategyModule();
        var context = BuildContext(
            ask: 1.3m,
            resistance: 1.2m,
            fibonacciLevel: 0.30m);

        var signal = await module.EvaluateAsync(context, CancellationToken.None);

        Assert.Equal(SignalDirection.Sell, signal.Direction);
    }

    private static StrategyContext BuildContext(
        decimal bid = 1.1m,
        decimal ask = 1.1001m,
        decimal ema20 = 1.2m,
        decimal ema50 = 1.1m,
        decimal ema200 = 1.0m,
        decimal bollingerUpper = 1.1003m,
        decimal bollingerLower = 1.0997m,
        decimal support = 1.0995m,
        decimal resistance = 1.1005m,
        decimal fibonacciLevel = 0.62m)
    {
        return new StrategyContext(
            new TickData(new Symbol("EURUSD"), bid, ask, DateTime.UtcNow),
            ema20,
            ema50,
            ema200,
            bollingerUpper,
            bollingerLower,
            support,
            resistance,
            fibonacciLevel);
    }
}
