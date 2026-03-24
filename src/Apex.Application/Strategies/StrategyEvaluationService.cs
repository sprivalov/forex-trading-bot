using Apex.Application.AI;
using Apex.Application.MarketData;
using Apex.Application.Risk;
using Apex.Domain.Strategies;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Strategies;

public readonly record struct StrategyEvaluationRequest(
    decimal Bid,
    decimal Ask,
    decimal Ema20,
    decimal Ema50,
    decimal Ema200,
    decimal BollingerUpper,
    decimal BollingerLower,
    decimal Support,
    decimal Resistance,
    decimal FibonacciLevel,
    decimal Volatility,
    string Session,
    decimal Rsi,
    bool RiskLocked,
    string ScorerMode,
    float? ForcedProbabilityOverride = null);

public readonly record struct StrategyEvaluationModuleSignal(
    StrategyModuleType Module,
    int Priority,
    SignalDirection Direction,
    string SourceLabel);

public readonly record struct StrategyEvaluationResult(
    SignalDirection ResolvedDirection,
    StrategyModuleType? Source,
    float Probability,
    bool PassedConfidence,
    bool PassedRisk,
    string FinalStatus,
    string ScorerMode,
    IReadOnlyList<StrategyEvaluationModuleSignal> ModuleSignals);

public interface IStrategyEvaluationService
{
    ValueTask<StrategyEvaluationResult> EvaluateAsync(StrategyEvaluationRequest request, CancellationToken cancellationToken);
}

public sealed class StrategyEvaluationService(
    IConfidenceScorer confidenceScorer,
    IStrategyModuleFactory? moduleFactory = null,
    StrategyImplementationOptions? implementationOptions = null) : IStrategyEvaluationService
{
    public async ValueTask<StrategyEvaluationResult> EvaluateAsync(StrategyEvaluationRequest request, CancellationToken cancellationToken)
    {
        var tick = new TickData(new Symbol("EURUSD"), request.Bid, request.Ask, DateTime.UtcNow);
        var fallbackModules = new IStrategyModule[]
        {
            new ScalperStrategyModule(),
            new SwingStrategyModule(),
            new TrendStrategyModule()
        };
        var mode = implementationOptions?.ImplementationMode ?? StrategyImplementationMode.Legacy;
        var modules = moduleFactory?.CreateModules(mode) ?? fallbackModules;

        var context = new StrategyContext(
            tick,
            request.Ema20,
            request.Ema50,
            request.Ema200,
            request.BollingerUpper,
            request.BollingerLower,
            request.Support,
            request.Resistance,
            request.FibonacciLevel);

        var features = new MarketFeatures(request.Volatility, request.Session, request.Rsi, request.Ask - request.Bid);
        ISignalResolver resolver = mode == StrategyImplementationMode.HybridCompare
            ? new HybridCompareSignalResolver(new PriorityChainSignalResolver(), implementationOptions?.HybridTrendAuthority ?? HybridTrendAuthority.Legacy)
            : new PriorityChainSignalResolver();
        var pipeline = new StrategyPipelineExecutor(
            modules,
            resolver,
            confidenceScorer,
            new RequestRiskGate(request.RiskLocked),
            ConfidenceThresholdPolicy.Default);
        var result = await pipeline.ExecuteAsync(
            context,
            tick,
            features,
            request.ForcedProbabilityOverride,
            cancellationToken);

        var moduleSignals = result.ModuleSignals
            .Select(signal => new StrategyEvaluationModuleSignal(
                signal.Source,
                signal.Source switch
                {
                    StrategyModuleType.Trend => 1,
                    StrategyModuleType.Swing => 2,
                    _ => 3
                },
                signal.Direction,
                signal.SourceLabel))
            .OrderBy(x => x.Priority)
            .ToList();

        return new StrategyEvaluationResult(
            result.ResolvedSignal.Direction,
            result.ResolvedSignal.Source,
            result.Probability,
            result.PassedConfidence,
            result.PassedRisk,
            result.FinalStatus,
            request.ScorerMode,
            moduleSignals);
    }

    private sealed class RequestRiskGate(bool riskLocked) : IStrategyRiskGate
    {
        public ValueTask<RiskGateDecision> EvaluateAsync(ResolvedSignal signal, TickData tick, CancellationToken cancellationToken)
            => ValueTask.FromResult(riskLocked
                ? new RiskGateDecision(false, "risk_locked")
                : new RiskGateDecision(true, "accepted"));
    }
}
