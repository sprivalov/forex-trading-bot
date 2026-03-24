using Apex.Application.Strategies;

namespace Apex.Application.Orchestration;

public enum SignalDecisionStatus
{
    Approved = 0,
    Neutral = 1,
    KilledByConfidence = 2,
    KilledByRisk = 3
}

public readonly record struct StrategyDecision(
    ResolvedSignal ResolvedSignal,
    SignalDecisionStatus Status,
    float ConfidenceProbability,
    string Reason);

public interface IStrategyDecisionSink
{
    ValueTask PublishAsync(StrategyDecision decision, CancellationToken cancellationToken);
}

public sealed class NullStrategyDecisionSink : IStrategyDecisionSink
{
    public ValueTask PublishAsync(StrategyDecision decision, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}
