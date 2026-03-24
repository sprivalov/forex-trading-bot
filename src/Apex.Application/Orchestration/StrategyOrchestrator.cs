using System.Threading.Channels;
using Apex.Application.AI;
using Apex.Application.MarketData;
using Apex.Application.Risk;
using Apex.Application.Strategies;
using Apex.Domain.Strategies;

namespace Apex.Application.Orchestration;

public sealed class StrategyOrchestrator
{
    private readonly ChannelReader<TickData> _reader;
    private readonly ILivePriceSink _livePriceSink;
    private readonly IReadOnlyList<IStrategyModule> _strategyModules;
    private readonly IMarketFeatureProvider _marketFeatureProvider;
    private readonly IStrategyDecisionSink _decisionSink;
    private readonly StrategyPipelineExecutor _pipelineExecutor;

    public StrategyOrchestrator(
        ChannelReader<TickData> reader,
        ILivePriceSink livePriceSink,
        StrategyOrchestratorDependencies? dependencies = null)
    {
        dependencies ??= StrategyOrchestratorDependencies.Default;
        _reader = reader;
        _livePriceSink = livePriceSink;
        _strategyModules = dependencies.StrategyModules;
        _marketFeatureProvider = dependencies.MarketFeatureProvider;
        _decisionSink = dependencies.DecisionSink;
        _pipelineExecutor = new StrategyPipelineExecutor(
            _strategyModules,
            dependencies.SignalResolver,
            dependencies.ConfidenceScorer,
            dependencies.RiskGate,
            dependencies.ThresholdPolicy);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await foreach (var tick in _reader.ReadAllAsync(cancellationToken))
        {
            await _livePriceSink.PublishAsync(tick, cancellationToken);
            if (_strategyModules.Count == 0)
            {
                continue;
            }

            var features = await _marketFeatureProvider.GetAsync(tick, cancellationToken);
            var context = BuildContext(tick, features);
            var result = await _pipelineExecutor.ExecuteAsync(
                context,
                tick,
                features,
                forcedProbabilityOverride: null,
                cancellationToken);
            var status = result.FinalStatus switch
            {
                "neutral" => SignalDecisionStatus.Neutral,
                "killed_by_confidence" => SignalDecisionStatus.KilledByConfidence,
                "killed_by_risk" => SignalDecisionStatus.KilledByRisk,
                _ => SignalDecisionStatus.Approved
            };
            await _decisionSink.PublishAsync(
                new StrategyDecision(result.ResolvedSignal, status, result.Probability, result.Reason),
                cancellationToken);
        }
    }

    private static StrategyContext BuildContext(TickData tick, MarketFeatures features)
    {
        var mid = (tick.Bid + tick.Ask) / 2m;
        var spread = tick.Ask - tick.Bid;
        return new StrategyContext(
            tick,
            Ema20: mid + (spread * 2m),
            Ema50: mid + spread,
            Ema200: mid,
            BollingerUpper: tick.Ask + spread,
            BollingerLower: tick.Bid - spread,
            Support: tick.Bid - (spread * 2m),
            Resistance: tick.Ask + (spread * 2m),
            FibonacciLevel: features.Rsi / 100m);
    }

    private sealed class AllowAllRiskGate : IStrategyRiskGate
    {
        public ValueTask<RiskGateDecision> EvaluateAsync(ResolvedSignal signal, TickData tick, CancellationToken cancellationToken)
            => ValueTask.FromResult(new RiskGateDecision(true, "accepted"));
    }

    public sealed record StrategyOrchestratorDependencies(
        IReadOnlyList<IStrategyModule> StrategyModules,
        ISignalResolver SignalResolver,
        IMarketFeatureProvider MarketFeatureProvider,
        IConfidenceScorer ConfidenceScorer,
        IStrategyRiskGate RiskGate,
        IStrategyDecisionSink DecisionSink,
        ConfidenceThresholdPolicy ThresholdPolicy)
    {
        public static StrategyOrchestratorDependencies Default { get; } = new(
            [],
            new PriorityChainSignalResolver(),
            new DefaultMarketFeatureProvider(),
            new DefaultConfidenceScorer(),
            new AllowAllRiskGate(),
            new NullStrategyDecisionSink(),
            ConfidenceThresholdPolicy.Default);
    }
}
