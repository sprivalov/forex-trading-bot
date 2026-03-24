using Apex.Domain.Market;

namespace Apex.Application.Tests.Backtesting;

public sealed class SpreadPolicyTests
{
    [Fact]
    public void Apply_WidensSpreadByOnePointFive_WhenAtrIsHigh()
    {
        var policy = new SpreadPolicy(highVolatilityAtrThreshold: 0.0010m, highVolatilityMultiplier: 1.5m);

        var result = policy.Apply(1.1000m, 1.1002m, atr: 0.0012m);

        Assert.Equal(1.1000m, result.Bid);
        Assert.Equal(1.1003m, result.Ask);
    }

    [Fact]
    public void Apply_LeavesSpreadUnchanged_WhenAtrIsNotHigh()
    {
        var policy = new SpreadPolicy(highVolatilityAtrThreshold: 0.0010m, highVolatilityMultiplier: 1.5m);

        var result = policy.Apply(1.1000m, 1.1002m, atr: 0.0008m);

        Assert.Equal(1.1000m, result.Bid);
        Assert.Equal(1.1002m, result.Ask);
    }
}
