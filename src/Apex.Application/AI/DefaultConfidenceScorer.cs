namespace Apex.Application.AI;

public sealed class DefaultConfidenceScorer : IConfidenceScorer
{
    public ValueTask<float> ScoreAsync(MarketFeatures features, CancellationToken cancellationToken)
        => ValueTask.FromResult(1.0f);
}
