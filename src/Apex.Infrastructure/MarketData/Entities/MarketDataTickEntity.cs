namespace Apex.Infrastructure.MarketData.Entities;

public sealed class MarketDataTickEntity
{
    public long Id { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
    public decimal Bid { get; set; }
    public decimal Ask { get; set; }
}
