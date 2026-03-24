using Apex.Application.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Apex.Infrastructure.AI;

public sealed class ConfidenceScorerFactory(
    IOptions<MlNetConfidenceScorerOptions> optionsAccessor,
    ILogger<ConfidenceScorerFactory> logger)
{
    public IConfidenceScorer Create()
    {
        var options = optionsAccessor.Value;
        logger.LogInformation("Initializing confidence scorer with mode {Mode}.", options.Mode);
        return options.Mode switch
        {
            AiScoringMode.Mock => new FixedProbabilityConfidenceScorer(options.MockProbability),
            AiScoringMode.TinyModel => new TinyModelConfidenceScorer(),
            AiScoringMode.Model => new MlNetConfidenceScorer(optionsAccessor),
            AiScoringMode.Demo => new DemoProbabilityConfidenceScorer(),
            _ => throw new InvalidOperationException($"Unsupported AI scoring mode '{options.Mode}'.")
        };
    }
}

public sealed class FixedProbabilityConfidenceScorer(float probability) : IConfidenceScorer
{
    public ValueTask<float> ScoreAsync(MarketFeatures features, CancellationToken cancellationToken)
        => ValueTask.FromResult(probability);
}

public sealed class TinyModelConfidenceScorer : IConfidenceScorer
{
    public ValueTask<float> ScoreAsync(MarketFeatures features, CancellationToken cancellationToken)
    {
        // Tiny deterministic model for dev/test where we avoid large artifacts.
        var sessionBias = features.Session switch
        {
            "London" => 0.08m,
            "NewYork" => 0.05m,
            "Asia" => -0.04m,
            _ => 0m
        };
        var score = 0.50m
            + sessionBias
            + ((features.Rsi - 50m) / 500m)
            - (features.Volatility * 5m)
            - (features.Spread * 50m);
        var bounded = decimal.Clamp(score, 0.01m, 0.99m);
        return ValueTask.FromResult((float)bounded);
    }
}
