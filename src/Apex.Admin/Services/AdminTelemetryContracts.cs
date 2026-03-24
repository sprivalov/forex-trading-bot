namespace Apex.Admin.Services;

public sealed record CandlePoint(
    DateTime TimestampUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    bool AiTriggered,
    bool TechnicalTriggered);

public sealed record TradeTelemetryUpdate(
    decimal Pnl,
    DateTime TradeEventUtc,
    DateTime DisplayedAtUtc,
    IReadOnlyList<CandlePoint> Candles,
    DemoBalanceSnapshot? Balance);

public sealed record DemoBalanceSnapshot(
    decimal Balance,
    decimal Equity,
    decimal FreeMargin,
    decimal UsedMargin,
    decimal RealizedPnl,
    decimal UnrealizedPnl,
    DateTime UpdatedAtUtc);

public sealed record DemoBalanceHistoryPoint(
    DateTime TimestampUtc,
    decimal Balance,
    decimal Equity,
    decimal FreeMargin);
