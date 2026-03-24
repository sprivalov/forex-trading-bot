namespace Apex.Application.AI;

public readonly record struct MarketFeatures(
    decimal Volatility,
    string Session,
    decimal Rsi,
    decimal Spread);

public interface IMarketFeatureProvider
{
    ValueTask<MarketFeatures> GetAsync(Apex.Application.MarketData.TickData tick, CancellationToken cancellationToken);
}

public interface IConfidenceScorer
{
    ValueTask<float> ScoreAsync(MarketFeatures features, CancellationToken cancellationToken);
}

public readonly record struct ConfidenceThresholdPolicy(float MinimumProbability)
{
    public static ConfidenceThresholdPolicy Default => new(0.65f);

    public bool Allows(float probability) => probability >= MinimumProbability;
}
