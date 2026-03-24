namespace Apex.Admin.Services;

/// <summary>
/// Seeded Brownian price walk for demo tick generation. Testable in isolation.
/// </summary>
public static class DemoPriceWalker
{
    public const decimal BaseMid = 1.10000m;
    public const decimal MinMid = 1.09500m;
    public const decimal MaxMid = 1.10500m;

    public static (decimal Bid, decimal Ask) Next(ref decimal mid, Random rng)
        => Next(ref mid, rng, BaseMid, MinMid, MaxMid, 0.00060m, 5);

    public static (decimal Bid, decimal Ask) Next(
        ref decimal mid, Random rng,
        decimal baseMid, decimal minMid, decimal maxMid,
        decimal noiseScale, int priceDecimals)
    {
        var noise = ((decimal)(rng.NextDouble() - 0.5)) * noiseScale;
        var reversion = (baseMid - mid) * 0.002m;
        mid += noise + reversion;
        mid = Math.Clamp(mid, minMid, maxMid);

        var spreadPips = 0.00008m + (decimal)rng.NextDouble() * 0.00007m;
        var bid = Math.Round(mid - spreadPips / 2, priceDecimals);
        var ask = Math.Round(mid + spreadPips / 2, priceDecimals);
        return (bid, ask);
    }

    public static readonly DemoPairConfig[] DemoPairs =
    [
        new("EURUSD", 1.10000m, 1.09500m, 1.10500m, 0.00060m, 5),
        new("GBPUSD", 1.27500m, 1.27000m, 1.28000m, 0.00080m, 5),
        new("USDJPY", 149.500m, 149.000m, 150.000m, 0.060m, 3),
        new("AUDUSD", 0.66500m, 0.66000m, 0.67000m, 0.00050m, 5),
    ];

    public sealed record DemoPairConfig(
        string Symbol, decimal BaseMid, decimal MinMid, decimal MaxMid,
        decimal NoiseScale, int PriceDecimals);
}
