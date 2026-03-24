using Apex.Domain.ValueObjects;

namespace Apex.Domain.MarketData;

public readonly record struct DomainOhlcv(
    Symbol Symbol,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    DateTime TimestampUtc,
    bool IsAdjusted);
