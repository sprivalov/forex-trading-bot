using Apex.Domain.ValueObjects;

namespace Apex.Domain.MarketData;

public readonly record struct DataAnomalyEvent(
    Symbol Symbol,
    DateOnly DateUtc,
    decimal PrimaryClose,
    decimal SecondaryClose,
    decimal Delta,
    decimal Threshold,
    string CorrelationId);
