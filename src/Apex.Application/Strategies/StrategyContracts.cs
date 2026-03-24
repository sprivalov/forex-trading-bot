using Apex.Application.MarketData;
using Apex.Domain.Strategies;

namespace Apex.Application.Strategies;

public readonly record struct StrategyContext(
    TickData Tick,
    decimal Ema20,
    decimal Ema50,
    decimal Ema200,
    decimal BollingerUpper,
    decimal BollingerLower,
    decimal Support,
    decimal Resistance,
    decimal FibonacciLevel);

public readonly record struct StrategySignal(
    StrategyModuleType Source,
    SignalDirection Direction,
    string Rationale,
    string SourceLabel = "Legacy");

public readonly record struct ResolvedSignal(
    StrategyModuleType? Source,
    SignalDirection Direction,
    string Rationale);

public interface IStrategyModule
{
    StrategyModuleType ModuleType { get; }
    ValueTask<StrategySignal> EvaluateAsync(StrategyContext context, CancellationToken cancellationToken);
}

public interface ISignalResolver
{
    ResolvedSignal Resolve(IReadOnlyList<StrategySignal> signals);
}

public enum StrategyImplementationMode
{
    Legacy = 0,
    Trady = 1,
    HybridCompare = 2
}

public enum HybridTrendAuthority
{
    Legacy = 0,
    Trady = 1
}

public sealed class StrategyImplementationOptions
{
    public StrategyImplementationMode ImplementationMode { get; set; } = StrategyImplementationMode.Legacy;
    public int WarmupBars { get; set; } = 200;
    public HybridTrendAuthority HybridTrendAuthority { get; set; } = HybridTrendAuthority.Legacy;
}

public readonly record struct TrendIndicatorSnapshot(
    decimal EmaFast,
    decimal EmaMid,
    decimal EmaSlow,
    bool HasSufficientHistory);

public interface IIndicatorEngine
{
    TrendIndicatorSnapshot EvaluateTrend(StrategyContext context);
}

public interface IStrategyModuleFactory
{
    IReadOnlyList<IStrategyModule> CreateModules(StrategyImplementationMode mode);
}
