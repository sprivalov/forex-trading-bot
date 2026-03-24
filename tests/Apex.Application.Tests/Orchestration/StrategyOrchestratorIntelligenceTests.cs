using System.Threading.Channels;
using Apex.Application.AI;
using Apex.Application.MarketData;
using Apex.Application.Orchestration;
using Apex.Application.Risk;
using Apex.Application.Strategies;
using Apex.Domain.Strategies;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.Orchestration;

public sealed class StrategyOrchestratorIntelligenceTests
{
    [Fact]
    public async Task RunAsync_KillsSignalWhenConfidenceBelowThreshold()
    {
        var channel = Channel.CreateUnbounded<TickData>();
        var sink = new FakeLivePriceSink();
        var decisionSink = new FakeStrategyDecisionSink();
        var dependencies = new StrategyOrchestrator.StrategyOrchestratorDependencies(
            [new StaticSignalModule(StrategyModuleType.Trend, SignalDirection.Buy)],
            new PriorityChainSignalResolver(),
            new StaticFeatureProvider(),
            new StubConfidenceScorer(0.64f),
            new AllowAllRiskGate(),
            decisionSink,
            ConfidenceThresholdPolicy.Default);
        var orchestrator = new StrategyOrchestrator(
            channel.Reader,
            sink,
            dependencies);

        var runTask = orchestrator.RunAsync(CancellationToken.None);
        await channel.Writer.WriteAsync(new TickData(new Symbol("EURUSD"), 1.1m, 1.1001m, DateTime.UtcNow));
        channel.Writer.Complete();
        await runTask;

        Assert.Single(decisionSink.Decisions);
        Assert.Equal(SignalDecisionStatus.KilledByConfidence, decisionSink.Decisions[0].Status);
    }

    [Fact]
    public async Task RunAsync_AllowsSignalWhenConfidenceAndRiskPass()
    {
        var channel = Channel.CreateUnbounded<TickData>();
        var sink = new FakeLivePriceSink();
        var decisionSink = new FakeStrategyDecisionSink();
        var dependencies = new StrategyOrchestrator.StrategyOrchestratorDependencies(
            [new StaticSignalModule(StrategyModuleType.Trend, SignalDirection.Sell)],
            new PriorityChainSignalResolver(),
            new StaticFeatureProvider(),
            new StubConfidenceScorer(0.90f),
            new AllowAllRiskGate(),
            decisionSink,
            ConfidenceThresholdPolicy.Default);
        var orchestrator = new StrategyOrchestrator(
            channel.Reader,
            sink,
            dependencies);

        var runTask = orchestrator.RunAsync(CancellationToken.None);
        await channel.Writer.WriteAsync(new TickData(new Symbol("EURUSD"), 1.1m, 1.1001m, DateTime.UtcNow));
        channel.Writer.Complete();
        await runTask;

        Assert.Single(decisionSink.Decisions);
        Assert.Equal(SignalDecisionStatus.Approved, decisionSink.Decisions[0].Status);
        Assert.Equal(SignalDirection.Sell, decisionSink.Decisions[0].ResolvedSignal.Direction);
    }

    private sealed class FakeLivePriceSink : ILivePriceSink
    {
        public ValueTask PublishAsync(TickData tickData, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private sealed class FakeStrategyDecisionSink : IStrategyDecisionSink
    {
        public List<StrategyDecision> Decisions { get; } = [];

        public ValueTask PublishAsync(StrategyDecision decision, CancellationToken cancellationToken)
        {
            Decisions.Add(decision);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class StaticFeatureProvider : IMarketFeatureProvider
    {
        public ValueTask<MarketFeatures> GetAsync(TickData tick, CancellationToken cancellationToken)
            => ValueTask.FromResult(new MarketFeatures(0.001m, "London", 50m, tick.Ask - tick.Bid));
    }

    private sealed class StubConfidenceScorer(float probability) : IConfidenceScorer
    {
        public ValueTask<float> ScoreAsync(MarketFeatures features, CancellationToken cancellationToken)
            => ValueTask.FromResult(probability);
    }

    private sealed class AllowAllRiskGate : IStrategyRiskGate
    {
        public ValueTask<RiskGateDecision> EvaluateAsync(ResolvedSignal signal, TickData tick, CancellationToken cancellationToken)
            => ValueTask.FromResult(new RiskGateDecision(true, "accepted"));
    }

    private sealed class StaticSignalModule(StrategyModuleType module, SignalDirection direction) : IStrategyModule
    {
        public StrategyModuleType ModuleType => module;

        public ValueTask<StrategySignal> EvaluateAsync(StrategyContext context, CancellationToken cancellationToken)
            => ValueTask.FromResult(new StrategySignal(module, direction, "static"));
    }
}
