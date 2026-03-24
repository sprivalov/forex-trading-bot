using Apex.Application.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.MarketData;

public sealed class BackfillSlicePlannerTests
{
    [Fact]
    public void BuildHourlySlices_ReturnsDeterministicMonotonicPartitions()
    {
        var symbol = new Symbol("EURUSD");
        var startUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 1, 1, 3, 30, 0, DateTimeKind.Utc);

        var slices = BackfillSlicePlanner.BuildHourlySlices(symbol, startUtc, endUtc);

        Assert.Equal(4, slices.Count);
        Assert.Equal(0, slices[0].Sequence);
        Assert.Equal(3, slices[^1].Sequence);
        Assert.Equal(startUtc, slices[0].StartUtc);
        Assert.Equal(endUtc, slices[^1].EndUtc);
        for (var i = 1; i < slices.Count; i++)
        {
            Assert.Equal(slices[i - 1].EndUtc, slices[i].StartUtc);
            Assert.True(slices[i].StartUtc < slices[i].EndUtc);
        }
    }
}
