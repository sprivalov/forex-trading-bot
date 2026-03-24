using Apex.Domain.ValueObjects;

namespace Apex.Application.MarketData;

public readonly record struct MarketDataWindow(
    Symbol Symbol,
    DateTime StartUtc,
    DateTime EndUtc);
