namespace Apex.Infrastructure.MarketData;

internal static class HttpRetryBackoff
{
    public static TimeSpan NextExponential(TimeSpan current, TimeSpan max)
    {
        var nextMs = Math.Min(max.TotalMilliseconds, Math.Max(1d, current.TotalMilliseconds * 2d));
        return TimeSpan.FromMilliseconds(nextMs);
    }
}
