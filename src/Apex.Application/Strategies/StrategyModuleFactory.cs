using Apex.Domain.Strategies;

namespace Apex.Application.Strategies;

public sealed class StrategyModuleFactory(
    IReadOnlyList<IStrategyModule> legacyModules,
    IReadOnlyList<IStrategyModule> tradyModules) : IStrategyModuleFactory
{
    public IReadOnlyList<IStrategyModule> CreateModules(StrategyImplementationMode mode)
    {
        return mode switch
        {
            StrategyImplementationMode.Legacy => legacyModules,
            StrategyImplementationMode.Trady => tradyModules,
            StrategyImplementationMode.HybridCompare => BuildHybridModules(),
            _ => legacyModules
        };
    }

    private IReadOnlyList<IStrategyModule> BuildHybridModules()
    {
        var trendModules = new List<IStrategyModule>(capacity: 2);
        var fallbackModules = new List<IStrategyModule>(capacity: legacyModules.Count);
        foreach (var legacyModule in legacyModules)
        {
            if (legacyModule.ModuleType == StrategyModuleType.Trend)
            {
                trendModules.Add(legacyModule);
                continue;
            }

            fallbackModules.Add(legacyModule);
        }

        foreach (var tradyModule in tradyModules)
        {
            if (tradyModule.ModuleType == StrategyModuleType.Trend)
            {
                trendModules.Add(tradyModule);
            }
        }

        fallbackModules.AddRange(trendModules);
        return fallbackModules;
    }
}

public sealed class TradyTrendStrategyModule(IIndicatorEngine indicatorEngine) : IStrategyModule
{
    public StrategyModuleType ModuleType => StrategyModuleType.Trend;

    public ValueTask<StrategySignal> EvaluateAsync(StrategyContext context, CancellationToken cancellationToken)
    {
        var snapshot = indicatorEngine.EvaluateTrend(context);
        if (!snapshot.HasSufficientHistory)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Neutral, "trady_warmup", "Trady"));
        }

        if (snapshot.EmaFast > snapshot.EmaMid && snapshot.EmaMid > snapshot.EmaSlow)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Buy, "trady_ema_cross_buy", "Trady"));
        }

        if (snapshot.EmaFast < snapshot.EmaMid && snapshot.EmaMid < snapshot.EmaSlow)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Sell, "trady_ema_cross_sell", "Trady"));
        }

        return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Neutral, "trady_neutral", "Trady"));
    }
}
