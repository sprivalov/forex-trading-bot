using Apex.Domain.Strategies;

namespace Apex.Application.Strategies;

public sealed class HybridCompareSignalResolver(
    ISignalResolver fallbackResolver,
    HybridTrendAuthority authority) : ISignalResolver
{
    public ResolvedSignal Resolve(IReadOnlyList<StrategySignal> signals)
    {
        var trendSignals = signals
            .Where(x => x.Source == StrategyModuleType.Trend && x.Direction != SignalDirection.Neutral)
            .ToArray();
        if (trendSignals.Length == 0)
        {
            return fallbackResolver.Resolve(signals);
        }

        var legacy = trendSignals.FirstOrDefault(x => x.SourceLabel == "Legacy");
        var trady = trendSignals.FirstOrDefault(x => x.SourceLabel == "Trady");
        if (legacy.Direction != SignalDirection.Neutral && trady.Direction != SignalDirection.Neutral)
        {
            if (legacy.Direction == trady.Direction)
            {
                return new ResolvedSignal(StrategyModuleType.Trend, legacy.Direction, "hybrid_compare_match");
            }

            return authority == HybridTrendAuthority.Trady
                ? new ResolvedSignal(StrategyModuleType.Trend, trady.Direction, "hybrid_compare_mismatch_trady_authoritative")
                : new ResolvedSignal(StrategyModuleType.Trend, legacy.Direction, "hybrid_compare_mismatch_legacy_authoritative");
        }

        if (legacy.Direction != SignalDirection.Neutral)
        {
            return new ResolvedSignal(StrategyModuleType.Trend, legacy.Direction, "hybrid_compare_legacy_only");
        }

        if (trady.Direction != SignalDirection.Neutral)
        {
            return new ResolvedSignal(StrategyModuleType.Trend, trady.Direction, "hybrid_compare_trady_only");
        }

        return fallbackResolver.Resolve(signals);
    }
}
