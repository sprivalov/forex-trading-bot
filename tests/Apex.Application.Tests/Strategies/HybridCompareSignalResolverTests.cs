using Apex.Application.Strategies;
using Apex.Domain.Strategies;

namespace Apex.Application.Tests.Strategies;

public sealed class HybridCompareSignalResolverTests
{
    [Fact]
    public void Resolve_ReturnsConfiguredAuthority_WhenTrendSignalsMismatch()
    {
        var resolver = new HybridCompareSignalResolver(new PriorityChainSignalResolver(), HybridTrendAuthority.Trady);
        var signals = new[]
        {
            new StrategySignal(StrategyModuleType.Trend, SignalDirection.Sell, "legacy_trend", "Legacy"),
            new StrategySignal(StrategyModuleType.Trend, SignalDirection.Buy, "trady_trend", "Trady")
        };

        var result = resolver.Resolve(signals);

        Assert.Equal(SignalDirection.Buy, result.Direction);
        Assert.Equal("hybrid_compare_mismatch_trady_authoritative", result.Rationale);
    }

    [Fact]
    public void Resolve_UsesFallback_WhenNoTrendSignals()
    {
        var resolver = new HybridCompareSignalResolver(new PriorityChainSignalResolver(), HybridTrendAuthority.Legacy);
        var signals = new[]
        {
            new StrategySignal(StrategyModuleType.Scalper, SignalDirection.Buy, "scalper_buy", "Legacy")
        };

        var result = resolver.Resolve(signals);

        Assert.Equal(SignalDirection.Buy, result.Direction);
        Assert.Equal(StrategyModuleType.Scalper, result.Source);
    }
}
