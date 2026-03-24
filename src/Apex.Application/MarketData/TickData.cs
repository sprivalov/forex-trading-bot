using Apex.Domain.ValueObjects;

namespace Apex.Application.MarketData;

public readonly record struct TickData(
    Symbol Symbol,
    decimal Bid,
    decimal Ask,
    DateTime TimestampUtc);
