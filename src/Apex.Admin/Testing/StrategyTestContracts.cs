using Apex.Domain.Strategies;

namespace Apex.Admin.Testing;

public sealed record StrategyEvaluateRequest(
    decimal Bid,
    decimal Ask,
    decimal Ema20,
    decimal Ema50,
    decimal Ema200,
    decimal BollingerUpper,
    decimal BollingerLower,
    decimal Support,
    decimal Resistance,
    decimal FibonacciLevel,
    decimal Volatility,
    string Session,
    decimal Rsi,
    bool RiskLocked,
    float ForcedProbability);

public sealed record StrategyEvaluateResponse(
    SignalDirection ResolvedDirection,
    StrategyModuleType? Source,
    float Probability,
    bool PassedConfidence,
    bool PassedRisk,
    string FinalStatus,
    string ScorerMode,
    IReadOnlyList<StrategyModuleSignalResponse> ModuleSignals);

public sealed record StrategyModuleSignalResponse(
    StrategyModuleType Module,
    int Priority,
    SignalDirection Direction,
    string SourceLabel);
