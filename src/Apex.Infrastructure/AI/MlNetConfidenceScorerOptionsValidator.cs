using Microsoft.Extensions.Options;

namespace Apex.Infrastructure.AI;

public sealed class MlNetConfidenceScorerOptionsValidator : IValidateOptions<MlNetConfidenceScorerOptions>
{
    public ValidateOptionsResult Validate(string? name, MlNetConfidenceScorerOptions options)
    {
        if (options.Mode == AiScoringMode.Mock)
        {
            return options.MockProbability is < 0f or > 1f
                ? ValidateOptionsResult.Fail("AI:MockProbability must be between 0.0 and 1.0 when AI:Mode is Mock.")
                : ValidateOptionsResult.Success;
        }

        if (options.Mode is AiScoringMode.TinyModel or AiScoringMode.Demo)
        {
            return ValidateOptionsResult.Success;
        }

        if (string.IsNullOrWhiteSpace(options.ModelPath))
        {
            return ValidateOptionsResult.Fail("AI:ModelPath is required when AI:Mode is Model.");
        }

        if (!File.Exists(options.ModelPath))
        {
            return ValidateOptionsResult.Fail($"AI model file not found at '{options.ModelPath}'.");
        }

        return ValidateOptionsResult.Success;
    }
}
