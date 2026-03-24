using Apex.Application.AI;
using Microsoft.Extensions.Options;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace Apex.Infrastructure.AI;

public sealed class MlNetConfidenceScorer : IConfidenceScorer
{
    private readonly PredictionEngine<ModelInput, ModelPrediction> _engine;
    private readonly object _predictLock = new();

    public MlNetConfidenceScorer(IOptions<MlNetConfidenceScorerOptions> optionsAccessor)
    {
        var options = optionsAccessor.Value;
        var mlContext = new MLContext(seed: 42);
        using var stream = File.OpenRead(options.ModelPath);
        var model = mlContext.Model.Load(stream, out _);
        _engine = mlContext.Model.CreatePredictionEngine<ModelInput, ModelPrediction>(model);
    }

    public ValueTask<float> ScoreAsync(MarketFeatures features, CancellationToken cancellationToken)
    {
        var input = new ModelInput
        {
            Volatility = (float)features.Volatility,
            Session = features.Session,
            Rsi = (float)features.Rsi,
            Spread = (float)features.Spread
        };
        ModelPrediction prediction;
        lock (_predictLock)
        {
            prediction = _engine.Predict(input);
        }
        return ValueTask.FromResult(prediction.Probability);
    }

    private sealed class ModelInput
    {
        public float Volatility { get; set; }
        public string Session { get; set; } = string.Empty;
        public float Rsi { get; set; }
        public float Spread { get; set; }
    }

    private sealed class ModelPrediction
    {
        [ColumnName("Probability")]
        public float Probability { get; set; }
    }
}

public enum AiScoringMode
{
    Model = 0,
    Mock = 1,
    TinyModel = 2,
    Demo = 3
}

public sealed class MlNetConfidenceScorerOptions
{
    public AiScoringMode Mode { get; init; } = AiScoringMode.Mock;
    public string ModelPath { get; init; } = string.Empty;
    public float MockProbability { get; init; } = 0.75f;
}
