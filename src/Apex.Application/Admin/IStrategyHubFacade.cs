using Apex.Application.Strategies;

namespace Apex.Application.Admin;

public interface IStrategyHubFacade
{
    ValueTask<StrategyEvaluationResult> EvaluateAsync(StrategyHubEvaluationInput input, CancellationToken cancellationToken);
}

public sealed record StrategyHubEvaluationInput(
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
    float? ForcedProbability);
