using Apex.Application.Strategies;
using Apex.Domain.Strategies;

namespace Apex.Application.Tests.Strategies;

public sealed class StrategyEvaluationServiceTests
{
    [Fact]
    public async Task EvaluateAsync_ReturnsResolvedSignalAndFinalStatus()
    {
        var service = new StrategyEvaluationService(new StubConfidenceScorer(0.9f));
        var request = new StrategyEvaluationRequest(
            Bid: 1.1m,
            Ask: 1.1001m,
            Ema20: 1.2m,
            Ema50: 1.1m,
            Ema200: 1.0m,
            BollingerUpper: 1.1003m,
            BollingerLower: 1.0997m,
            Support: 1.0995m,
            Resistance: 1.1005m,
            FibonacciLevel: 0.61m,
            Volatility: 0.002m,
            Session: "London",
            Rsi: 52m,
            RiskLocked: false,
            ScorerMode: "Mock");

        var result = await service.EvaluateAsync(request, CancellationToken.None);

        Assert.Equal(SignalDirection.Buy, result.ResolvedDirection);
        Assert.Equal("approved", result.FinalStatus);
        Assert.NotEmpty(result.ModuleSignals);
    }

    [Fact]
    public async Task EvaluateAsync_UsesForcedProbabilityOverrideWhenProvided()
    {
        var service = new StrategyEvaluationService(new StubConfidenceScorer(0.9f));
        var request = new StrategyEvaluationRequest(
            Bid: 1.1m,
            Ask: 1.1001m,
            Ema20: 1.2m,
            Ema50: 1.1m,
            Ema200: 1.0m,
            BollingerUpper: 1.1003m,
            BollingerLower: 1.0997m,
            Support: 1.0995m,
            Resistance: 1.1005m,
            FibonacciLevel: 0.61m,
            Volatility: 0.002m,
            Session: "London",
            Rsi: 52m,
            RiskLocked: false,
            ScorerMode: "Mock",
            ForcedProbabilityOverride: 0.3f);

        var result = await service.EvaluateAsync(request, CancellationToken.None);

        Assert.Equal("killed_by_confidence", result.FinalStatus);
        Assert.Equal(0.3f, result.Probability);
    }

    [Fact]
    public async Task EvaluateAsync_UsesModuleSourceLabel_WhenProvidedByModule()
    {
        var service = new StrategyEvaluationService(
            new StubConfidenceScorer(0.9f),
            new StubStrategyModuleFactory(
                new[]
                {
                    new StubStrategyModule(
                        StrategyModuleType.Trend,
                        SignalDirection.Buy,
                        "trady_ema_cross_buy",
                        "Trady")
                }),
            new StrategyImplementationOptions { ImplementationMode = StrategyImplementationMode.Trady });
        var request = new StrategyEvaluationRequest(
            Bid: 1.1m,
            Ask: 1.1001m,
            Ema20: 1.2m,
            Ema50: 1.1m,
            Ema200: 1.0m,
            BollingerUpper: 1.1003m,
            BollingerLower: 1.0997m,
            Support: 1.0995m,
            Resistance: 1.1005m,
            FibonacciLevel: 0.61m,
            Volatility: 0.002m,
            Session: "London",
            Rsi: 52m,
            RiskLocked: false,
            ScorerMode: "Mock");

        var result = await service.EvaluateAsync(request, CancellationToken.None);

        var signal = Assert.Single(result.ModuleSignals);
        Assert.Equal("Trady", signal.SourceLabel);
    }

    private sealed class StubConfidenceScorer(float probability) : Apex.Application.AI.IConfidenceScorer
    {
        public ValueTask<float> ScoreAsync(Apex.Application.AI.MarketFeatures features, CancellationToken cancellationToken)
            => ValueTask.FromResult(probability);
    }

    private sealed class StubStrategyModuleFactory(IReadOnlyList<IStrategyModule> modules) : IStrategyModuleFactory
    {
        public IReadOnlyList<IStrategyModule> CreateModules(StrategyImplementationMode mode) => modules;
    }

    private sealed class StubStrategyModule(
        StrategyModuleType moduleType,
        SignalDirection direction,
        string rationale,
        string sourceLabel) : IStrategyModule
    {
        public StrategyModuleType ModuleType => moduleType;

        public ValueTask<StrategySignal> EvaluateAsync(StrategyContext context, CancellationToken cancellationToken)
            => ValueTask.FromResult(new StrategySignal(moduleType, direction, rationale, sourceLabel));
    }
}
