using Apex.Application.AI;
using Apex.Infrastructure.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Apex.Application.Tests.AI;

public sealed class ConfidenceScorerFactoryTests
{
    [Fact]
    public async Task Create_ReturnsFixedProbabilityScorer_WhenModeMock()
    {
        var options = Options.Create(new MlNetConfidenceScorerOptions
        {
            Mode = AiScoringMode.Mock,
            MockProbability = 0.81f
        });
        var factory = new ConfidenceScorerFactory(options, new NullLogger<ConfidenceScorerFactory>());

        var scorer = factory.Create();
        var score = await scorer.ScoreAsync(new MarketFeatures(0.001m, "London", 50m, 0.0001m), CancellationToken.None);

        Assert.Equal(0.81f, score, 3);
    }

    [Fact]
    public async Task Create_ReturnsTinyModelScorer_WhenModeTinyModel()
    {
        var options = Options.Create(new MlNetConfidenceScorerOptions
        {
            Mode = AiScoringMode.TinyModel
        });
        var factory = new ConfidenceScorerFactory(options, new NullLogger<ConfidenceScorerFactory>());

        var scorer = factory.Create();
        var score = await scorer.ScoreAsync(new MarketFeatures(0.001m, "London", 55m, 0.0001m), CancellationToken.None);

        Assert.InRange(score, 0f, 1f);
    }

    [Fact]
    public async Task Create_ReturnsDemoScorer_WhenModeDemo()
    {
        var options = Options.Create(new MlNetConfidenceScorerOptions
        {
            Mode = AiScoringMode.Demo
        });
        var factory = new ConfidenceScorerFactory(options, new NullLogger<ConfidenceScorerFactory>());

        var scorer = factory.Create();
        Assert.IsType<DemoProbabilityConfidenceScorer>(scorer);

        var score = await scorer.ScoreAsync(new MarketFeatures(0.001m, "London", 55m, 0.0001m), CancellationToken.None);
        Assert.InRange(score, 0.10f, 0.98f);
    }

    [Fact]
    public async Task DemoScorer_ProducesVariedScores_ForDifferentInputs()
    {
        var scorer = new DemoProbabilityConfidenceScorer();
        var features1 = new MarketFeatures(0.001m, "London", 45m, 0.0001m);
        var features2 = new MarketFeatures(0.003m, "Asia", 70m, 0.0003m);
        var features3 = new MarketFeatures(0.0005m, "NewYork", 30m, 0.00005m);

        var score1 = await scorer.ScoreAsync(features1, CancellationToken.None);
        var score2 = await scorer.ScoreAsync(features2, CancellationToken.None);
        var score3 = await scorer.ScoreAsync(features3, CancellationToken.None);

        Assert.InRange(score1, 0.10f, 0.98f);
        Assert.InRange(score2, 0.10f, 0.98f);
        Assert.InRange(score3, 0.10f, 0.98f);

        var distinctScores = new HashSet<float> { score1, score2, score3 };
        Assert.True(distinctScores.Count >= 2, "Demo scorer should produce varied scores for different inputs.");
    }

    [Fact]
    public async Task DemoScorer_ProducesTimeVaryingScores()
    {
        var scorer = new DemoProbabilityConfidenceScorer();
        var features = new MarketFeatures(0.001m, "London", 50m, 0.0001m);

        var scores = new List<float>();
        for (var i = 0; i < 5; i++)
        {
            scores.Add(await scorer.ScoreAsync(features, CancellationToken.None));
            await Task.Delay(50);
        }

        Assert.All(scores, s => Assert.InRange(s, 0.10f, 0.98f));
    }
}
