using System.Collections.Concurrent;
using Apex.Application.Strategies;
using Trady.Analysis.Indicator;

namespace Apex.Infrastructure.Strategies;

public sealed class TradyIndicatorEngine(StrategyImplementationOptions options) : IIndicatorEngine
{
    private const int FastPeriod = 20;
    private const int MidPeriod = 50;
    private const int SlowPeriod = 200;
    private static readonly int MaxBufferSize = SlowPeriod * 3;
    private readonly ConcurrentDictionary<string, SymbolTrendState> _seriesBySymbol = new();
    private readonly int _warmupBars = Math.Max(options.WarmupBars, SlowPeriod);

    public TrendIndicatorSnapshot EvaluateTrend(StrategyContext context)
    {
        var close = (context.Tick.Bid + context.Tick.Ask) / 2m;
        var key = context.Tick.Symbol.Value;
        var state = _seriesBySymbol.GetOrAdd(key, _ => new SymbolTrendState());

        lock (state.Sync)
        {
            state.Closes.Add(close);
            if (state.Closes.Count > MaxBufferSize)
            {
                state.Closes.RemoveAt(0);
            }

            if (state.Closes.Count < _warmupBars)
            {
                return new TrendIndicatorSnapshot(0m, 0m, 0m, false);
            }

            return new TrendIndicatorSnapshot(
                ReadEma(state.FastEma, state.Closes.Count),
                ReadEma(state.MidEma, state.Closes.Count),
                ReadEma(state.SlowEma, state.Closes.Count),
                true);
        }
    }

    private static decimal ReadEma(ExponentialMovingAverageByTuple ema, int count)
    {
        var value = ema[count - 1];
        return value ?? 0m;
    }

    private sealed class SymbolTrendState
    {
        public object Sync { get; } = new();
        public List<decimal?> Closes { get; } = [];
        public ExponentialMovingAverageByTuple FastEma { get; }
        public ExponentialMovingAverageByTuple MidEma { get; }
        public ExponentialMovingAverageByTuple SlowEma { get; }

        public SymbolTrendState()
        {
            FastEma = new ExponentialMovingAverageByTuple(Closes, FastPeriod);
            MidEma = new ExponentialMovingAverageByTuple(Closes, MidPeriod);
            SlowEma = new ExponentialMovingAverageByTuple(Closes, SlowPeriod);
        }
    }
}
