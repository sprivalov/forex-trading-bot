namespace Apex.Admin.Testing;

public sealed record KillSwitchRequest(
    string? Reason = null,
    string? CorrelationId = null);

public sealed record TradeEventRequest(
    decimal PnlDelta,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    bool AiTriggered,
    bool TechnicalTriggered,
    DateTime TradeEventUtc);
