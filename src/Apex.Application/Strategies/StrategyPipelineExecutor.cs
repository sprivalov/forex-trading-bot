using Apex.Application.AI;
using Apex.Application.MarketData;
using Apex.Application.Risk;
using Apex.Domain.Strategies;

namespace Apex.Application.Strategies;

public readonly record struct StrategyPipelineResult(
    ResolvedSignal ResolvedSignal,
    float Probability,
    bool PassedConfidence,
    bool PassedRisk,
    string FinalStatus,
    string Reason,
    IReadOnlyList<StrategySignal> ModuleSignals);

public sealed class StrategyPipelineExecutor
{
    private readonly IReadOnlyList<IStrategyModule> _strategyModules;
    private readonly ISignalResolver _signalResolver;
    private readonly IConfidenceScorer _confidenceScorer;
    private readonly IStrategyRiskGate _riskGate;
    private readonly ConfidenceThresholdPolicy _thresholdPolicy;

    public StrategyPipelineExecutor(
        IReadOnlyList<IStrategyModule> strategyModules,
        ISignalResolver signalResolver,
        IConfidenceScorer confidenceScorer,
        IStrategyRiskGate riskGate,
        ConfidenceThresholdPolicy thresholdPolicy)
    {
        _strategyModules = strategyModules;
        _signalResolver = signalResolver;
        _confidenceScorer = confidenceScorer;
        _riskGate = riskGate;
        _thresholdPolicy = thresholdPolicy;
    }

    public async ValueTask<StrategyPipelineResult> ExecuteAsync(
        StrategyContext context,
        TickData tick,
        MarketFeatures features,
        float? forcedProbabilityOverride,
        CancellationToken cancellationToken)
    {
        var signals = new List<StrategySignal>(_strategyModules.Count);
        foreach (var module in _strategyModules)
        {
            signals.Add(await module.EvaluateAsync(context, cancellationToken));
        }

        var resolved = _signalResolver.Resolve(signals);
        if (resolved.Direction == SignalDirection.Neutral)
        {
            return new StrategyPipelineResult(
                resolved,
                0f,
                PassedConfidence: false,
                PassedRisk: true,
                FinalStatus: "neutral",
                Reason: resolved.Rationale,
                signals);
        }

        var probability = forcedProbabilityOverride ?? await _confidenceScorer.ScoreAsync(features, cancellationToken);
        if (!_thresholdPolicy.Allows(probability))
        {
            return new StrategyPipelineResult(
                resolved,
                probability,
                PassedConfidence: false,
                PassedRisk: true,
                FinalStatus: "killed_by_confidence",
                Reason: "confidence_below_threshold",
                signals);
        }

        var riskDecision = await _riskGate.EvaluateAsync(resolved, tick, cancellationToken);
        return new StrategyPipelineResult(
            resolved,
            probability,
            PassedConfidence: true,
            PassedRisk: riskDecision.IsAllowed,
            FinalStatus: riskDecision.IsAllowed ? "approved" : "killed_by_risk",
            Reason: riskDecision.Reason,
            signals);
    }
}
