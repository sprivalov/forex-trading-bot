using Apex.Application.AI;

namespace Apex.Infrastructure.AI;

/// <summary>
/// Time-varying scorer for demo mode. Produces sinusoidal + feature-driven
/// probabilities that change visibly across ticks so the strategy pipeline
/// and confidence gauge feel alive.
/// </summary>
public sealed class DemoProbabilityConfidenceScorer : IConfidenceScorer
{
    public ValueTask<float> ScoreAsync(MarketFeatures features, CancellationToken cancellationToken)
    {
        var timeFactor = DateTime.UtcNow.TimeOfDay.TotalSeconds;
        var sinWave = (decimal)Math.Sin(timeFactor / 30.0) * 0.15m;
        var cosWave = (decimal)Math.Cos(timeFactor / 17.0) * 0.08m;

        var sessionBias = features.Session switch
        {
            "London" => 0.10m,
            "NewYork" => 0.07m,
            "Asia" => -0.05m,
            _ => 0m
        };

        var rsiFactor = (features.Rsi - 50m) / 250m;
        var volatilityPenalty = features.Volatility * 3m;
        var spreadPenalty = features.Spread * 30m;

        var raw = 0.62m + sinWave + cosWave + sessionBias + rsiFactor
                  - volatilityPenalty - spreadPenalty;

        var bounded = decimal.Clamp(raw, 0.10m, 0.98m);
        return ValueTask.FromResult((float)bounded);
    }
}
