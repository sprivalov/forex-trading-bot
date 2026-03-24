using Apex.Admin.Pages;

namespace Apex.Admin.Tests;

public sealed class StrategyConfidenceTextFormatterTests
{
    [Fact]
    public void Format_AsPercentDisplay_RendersIntegerPercentagesWithoutRawExpressionText()
    {
        var result = StrategyConfidenceTextFormatter.Format(probability: 0.75f, threshold: 0.65f);

        Assert.Equal("Score: 75% | Thr: 65%", result);
        Assert.DoesNotContain("ToString(\"F0\")", result);
    }
}
