using Apex.Application.MarketData;
using Apex.Application.Strategies;
using Apex.Domain.Strategies;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.Strategies;

public sealed class StrategyModuleFactoryTests
{
    [Fact]
    public void CreateModules_ReturnsLegacy_WhenModeIsLegacy()
    {
        var factory = BuildFactory();

        var modules = factory.CreateModules(StrategyImplementationMode.Legacy);

        Assert.All(modules, module => Assert.DoesNotContain("Trady", module.GetType().Name));
    }

    [Fact]
    public void CreateModules_ReturnsTradyTrend_WhenModeIsTrady()
    {
        var factory = BuildFactory();

        var modules = factory.CreateModules(StrategyImplementationMode.Trady);

        var trend = Assert.Single(modules, x => x.ModuleType == StrategyModuleType.Trend);
        Assert.IsType<TradyTrendStrategyModule>(trend);
    }

    [Fact]
    public async Task TradyTrendStrategyModule_EmitsNeutralDuringWarmup()
    {
        var module = new TradyTrendStrategyModule(new StubIndicatorEngine(new TrendIndicatorSnapshot(0m, 0m, 0m, false)));

        var signal = await module.EvaluateAsync(BuildContext(), CancellationToken.None);

        Assert.Equal(SignalDirection.Neutral, signal.Direction);
        Assert.Equal("Trady", signal.SourceLabel);
    }

    [Fact]
    public void CreateModules_ReturnsBothTrendModules_WhenModeIsHybridCompare()
    {
        var factory = BuildFactory();

        var modules = factory.CreateModules(StrategyImplementationMode.HybridCompare);

        Assert.Equal(4, modules.Count);
        var trendModules = modules.Where(x => x.ModuleType == StrategyModuleType.Trend).ToArray();
        Assert.Equal(2, trendModules.Length);
        Assert.Contains(trendModules, x => x is TrendStrategyModule);
        Assert.Contains(trendModules, x => x is TradyTrendStrategyModule);
    }

    private static StrategyModuleFactory BuildFactory()
    {
        var legacy = new IStrategyModule[]
        {
            new ScalperStrategyModule(),
            new SwingStrategyModule(),
            new TrendStrategyModule()
        };
        var trady = new IStrategyModule[]
        {
            new ScalperStrategyModule(),
            new SwingStrategyModule(),
            new TradyTrendStrategyModule(new StubIndicatorEngine(new TrendIndicatorSnapshot(1.3m, 1.2m, 1.1m, true)))
        };
        return new StrategyModuleFactory(legacy, trady);
    }

    private static StrategyContext BuildContext()
        => new(
            new TickData(new Symbol("EURUSD"), 1.10m, 1.11m, DateTime.UtcNow),
            1.0m,
            1.0m,
            1.0m,
            1.0m,
            1.0m,
            1.0m,
            1.0m,
            0.5m);

    private sealed class StubIndicatorEngine(TrendIndicatorSnapshot snapshot) : IIndicatorEngine
    {
        public TrendIndicatorSnapshot EvaluateTrend(StrategyContext context) => snapshot;
    }
}
