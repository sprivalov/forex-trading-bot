using Apex.Infrastructure.AI;
using Microsoft.Extensions.Hosting;

namespace Apex.Engine.Configuration;

public static class AiModeSecurityGuard
{
    public static void EnsureAllowed(IHostEnvironment environment, MlNetConfidenceScorerOptions options)
    {
        if (!environment.IsDevelopment() && options.Mode != AiScoringMode.Model)
        {
            throw new InvalidOperationException(
                $"AI:Mode '{options.Mode}' is not allowed in '{environment.EnvironmentName}'. Use 'Model'.");
        }
    }
}
