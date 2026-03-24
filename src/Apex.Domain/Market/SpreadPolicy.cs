namespace Apex.Domain.Market;

public readonly record struct SpreadAdjustedQuote(decimal Bid, decimal Ask);

public sealed class SpreadPolicy
{
    private readonly decimal _highVolatilityAtrThreshold;
    private readonly decimal _highVolatilityMultiplier;

    public SpreadPolicy(decimal highVolatilityAtrThreshold, decimal highVolatilityMultiplier)
    {
        if (highVolatilityAtrThreshold < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(highVolatilityAtrThreshold));
        }

        if (highVolatilityMultiplier < 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(highVolatilityMultiplier));
        }

        _highVolatilityAtrThreshold = highVolatilityAtrThreshold;
        _highVolatilityMultiplier = highVolatilityMultiplier;
    }

    public SpreadAdjustedQuote Apply(decimal bid, decimal ask, decimal atr)
    {
        if (ask < bid)
        {
            throw new ArgumentOutOfRangeException(nameof(ask), "Ask must be greater than or equal to bid.");
        }

        var spread = ask - bid;
        if (atr >= _highVolatilityAtrThreshold)
        {
            spread = decimal.Round(spread * _highVolatilityMultiplier, 5, MidpointRounding.ToZero);
        }

        return new SpreadAdjustedQuote(bid, bid + spread);
    }
}
