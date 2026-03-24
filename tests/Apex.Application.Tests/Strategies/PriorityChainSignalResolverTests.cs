using Apex.Application.Strategies;
using Apex.Domain.Strategies;

namespace Apex.Application.Tests.Strategies;

public sealed class PriorityChainSignalResolverTests
{
    [Fact]
    public void Resolve_PrefersTrendOverOtherSignals()
    {
        var resolver = new PriorityChainSignalResolver();
        var signals = new[]
        {
            new StrategySignal(StrategyModuleType.Scalper, SignalDirection.Buy, "scalper"),
            new StrategySignal(StrategyModuleType.Swing, SignalDirection.Sell, "swing"),
            new StrategySignal(StrategyModuleType.Trend, SignalDirection.Buy, "trend")
        };

        var resolved = resolver.Resolve(signals);

        Assert.Equal(SignalDirection.Buy, resolved.Direction);
        Assert.Equal(StrategyModuleType.Trend, resolved.Source);
    }

    [Fact]
    public void Resolve_FallsBackToNeutralWhenNoSignals()
    {
        var resolver = new PriorityChainSignalResolver();

        var resolved = resolver.Resolve(Array.Empty<StrategySignal>());

        Assert.Equal(SignalDirection.Neutral, resolved.Direction);
    }
}
