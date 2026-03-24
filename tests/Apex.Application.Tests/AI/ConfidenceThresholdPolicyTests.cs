using Apex.Application.AI;

namespace Apex.Application.Tests.AI;

public sealed class ConfidenceThresholdPolicyTests
{
    [Theory]
    [InlineData(0.6499f, false)]
    [InlineData(0.6500f, true)]
    [InlineData(0.9000f, true)]
    public void Allows_EnforcesDefaultThreshold(float probability, bool expected)
    {
        var policy = ConfidenceThresholdPolicy.Default;

        var allowed = policy.Allows(probability);

        Assert.Equal(expected, allowed);
    }
}
