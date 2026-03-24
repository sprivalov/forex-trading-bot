namespace Apex.Infrastructure.MarketData.Entities;

public sealed class IngestionCheckpointEntity
{
    public int Id { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Timeframe { get; set; } = string.Empty;
    public DateTime WatermarkUtc { get; set; }
}
