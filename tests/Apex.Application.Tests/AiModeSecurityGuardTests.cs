using Apex.Engine.Configuration;
using Apex.Infrastructure.AI;
using Microsoft.Extensions.Hosting;

namespace Apex.Application.Tests;

public sealed class AiModeSecurityGuardTests
{
    [Fact]
    public void EnsureAllowed_Throws_WhenNonDevelopmentUsesMockMode()
    {
        var env = new FakeHostEnvironment { EnvironmentName = Environments.Production };
        var options = new MlNetConfidenceScorerOptions { Mode = AiScoringMode.Mock, MockProbability = 0.75f };

        Assert.Throws<InvalidOperationException>(() => AiModeSecurityGuard.EnsureAllowed(env, options));
    }

    [Fact]
    public void EnsureAllowed_DoesNotThrow_WhenDevelopmentUsesMockMode()
    {
        var env = new FakeHostEnvironment { EnvironmentName = Environments.Development };
        var options = new MlNetConfidenceScorerOptions { Mode = AiScoringMode.Mock, MockProbability = 0.75f };

        AiModeSecurityGuard.EnsureAllowed(env, options);
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "Apex.Engine";
        public string ContentRootPath { get; set; } = ".";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
