using Apex.Domain.ValueObjects;

namespace Apex.Domain.MarketData;

public readonly record struct DomainTick(
    Symbol Symbol,
    decimal Bid,
    decimal Ask,
    DateTime TimestampUtc);
