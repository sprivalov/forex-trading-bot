using Apex.Admin.Services;

namespace Apex.Application.Tests.Services;

public sealed class DemoPriceWalkerTests
{
    [Fact]
    public void Next_WithSeed42_ProducesAtLeast8DistinctBidValuesIn10Calls()
    {
        var rng = new Random(42);
        var mid = DemoPriceWalker.BaseMid;
        var bids = new HashSet<decimal>();
        for (var i = 0; i < 10; i++)
        {
            var (bid, _) = DemoPriceWalker.Next(ref mid, rng);
            bids.Add(bid);
        }
        Assert.True(bids.Count >= 8, $"Expected >= 8 distinct bids in 10 ticks, got {bids.Count}");
    }

    [Fact]
    public void Next_WithSeed42_BidStaysWithinBoundsOver1000Calls()
    {
        var rng = new Random(42);
        var mid = DemoPriceWalker.BaseMid;
        for (var i = 0; i < 1000; i++)
        {
            var (bid, ask) = DemoPriceWalker.Next(ref mid, rng);
            Assert.InRange(bid, DemoPriceWalker.MinMid - 0.0001m, DemoPriceWalker.MaxMid + 0.0001m);
            Assert.InRange(ask, DemoPriceWalker.MinMid - 0.0001m, DemoPriceWalker.MaxMid + 0.0001m);
        }
    }

    [Fact]
    public void Next_WithSeed42_ProducesBothIncreasingAndDecreasingMoves()
    {
        var rng = new Random(42);
        var mid = DemoPriceWalker.BaseMid;
        var previousBid = mid;
        var hasIncrease = false;
        var hasDecrease = false;
        for (var i = 0; i < 100 && (!hasIncrease || !hasDecrease); i++)
        {
            var (bid, _) = DemoPriceWalker.Next(ref mid, rng);
            if (bid > previousBid) hasIncrease = true;
            if (bid < previousBid) hasDecrease = true;
            previousBid = bid;
        }
        Assert.True(hasIncrease && hasDecrease, "Expected both increasing and decreasing price moves");
    }
}
