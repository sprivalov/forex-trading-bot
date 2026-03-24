using Apex.Domain.Strategies;

namespace Apex.Application.Strategies;

public sealed class ScalperStrategyModule : IStrategyModule
{
    public StrategyModuleType ModuleType => StrategyModuleType.Scalper;

    public ValueTask<StrategySignal> EvaluateAsync(StrategyContext context, CancellationToken cancellationToken)
    {
        if (context.Tick.Bid <= context.BollingerLower && context.FibonacciLevel <= 0.5m)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Buy, "m1_mean_reversion_buy"));
        }

        if (context.Tick.Ask >= context.BollingerUpper && context.FibonacciLevel >= 0.5m)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Sell, "m1_mean_reversion_sell"));
        }

        return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Neutral, "m1_neutral"));
    }
}

public sealed class SwingStrategyModule : IStrategyModule
{
    public StrategyModuleType ModuleType => StrategyModuleType.Swing;

    public ValueTask<StrategySignal> EvaluateAsync(StrategyContext context, CancellationToken cancellationToken)
    {
        if (context.Tick.Bid <= context.Support && context.FibonacciLevel >= 0.618m)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Buy, "h4_sr_fib_buy"));
        }

        if (context.Tick.Ask >= context.Resistance && context.FibonacciLevel <= 0.382m)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Sell, "h4_sr_fib_sell"));
        }

        return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Neutral, "h4_neutral"));
    }
}

public sealed class TrendStrategyModule : IStrategyModule
{
    public StrategyModuleType ModuleType => StrategyModuleType.Trend;

    public ValueTask<StrategySignal> EvaluateAsync(StrategyContext context, CancellationToken cancellationToken)
    {
        if (context.Ema20 > context.Ema50 && context.Ema50 > context.Ema200)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Buy, "d1_ema_cross_buy"));
        }

        if (context.Ema20 < context.Ema50 && context.Ema50 < context.Ema200)
        {
            return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Sell, "d1_ema_cross_sell"));
        }

        return ValueTask.FromResult(new StrategySignal(ModuleType, SignalDirection.Neutral, "d1_neutral"));
    }
}
