namespace Apex.Infrastructure.MarketData;

public sealed class MarketDataPersistenceOptions
{
    public string Mode { get; init; } = "InMemory";
    public string DataDirectory { get; init; } = "data/market-data";
    public string? ConnectionString { get; init; }
}

public static class MarketDataPersistenceModes
{
    public const string InMemory = "InMemory";
    public const string File = "File";
    public const string Postgres = "Postgres";
}
