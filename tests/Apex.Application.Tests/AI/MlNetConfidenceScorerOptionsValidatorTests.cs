using Apex.Infrastructure.AI;

namespace Apex.Application.Tests.AI;

public sealed class MlNetConfidenceScorerOptionsValidatorTests
{
    private readonly MlNetConfidenceScorerOptionsValidator _validator = new();

    [Fact]
    public void Validate_Fails_WhenModelModeWithoutPath()
    {
        var options = new MlNetConfidenceScorerOptions
        {
            Mode = AiScoringMode.Model,
            ModelPath = ""
        };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Validate_Succeeds_WhenMockModeProbabilityInRange()
    {
        var options = new MlNetConfidenceScorerOptions
        {
            Mode = AiScoringMode.Mock,
            MockProbability = 0.7f
        };

        var result = _validator.Validate(null, options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_Fails_WhenMockModeProbabilityOutOfRange()
    {
        var options = new MlNetConfidenceScorerOptions
        {
            Mode = AiScoringMode.Mock,
            MockProbability = 1.2f
        };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Validate_Succeeds_WhenDemoModeWithoutModelPath()
    {
        var options = new MlNetConfidenceScorerOptions
        {
            Mode = AiScoringMode.Demo,
            ModelPath = ""
        };

        var result = _validator.Validate(null, options);

        Assert.True(result.Succeeded);
    }
}
