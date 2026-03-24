using Apex.Domain.Strategies;

namespace Apex.Application.Strategies;

public sealed class PriorityChainSignalResolver : ISignalResolver
{
    public ResolvedSignal Resolve(IReadOnlyList<StrategySignal> signals)
    {
        if (signals.Count == 0)
        {
            return new ResolvedSignal(null, SignalDirection.Neutral, "no_signals");
        }

        var trend = signals.FirstOrDefault(s => s.Source == StrategyModuleType.Trend && s.Direction != SignalDirection.Neutral);
        if (trend.Direction != SignalDirection.Neutral)
        {
            return new ResolvedSignal(trend.Source, trend.Direction, trend.Rationale);
        }

        var swing = signals.FirstOrDefault(s => s.Source == StrategyModuleType.Swing && s.Direction != SignalDirection.Neutral);
        if (swing.Direction != SignalDirection.Neutral)
        {
            return new ResolvedSignal(swing.Source, swing.Direction, swing.Rationale);
        }

        var scalper = signals.FirstOrDefault(s => s.Source == StrategyModuleType.Scalper && s.Direction != SignalDirection.Neutral);
        if (scalper.Direction != SignalDirection.Neutral)
        {
            return new ResolvedSignal(scalper.Source, scalper.Direction, scalper.Rationale);
        }

        return new ResolvedSignal(null, SignalDirection.Neutral, "all_neutral");
    }
}
