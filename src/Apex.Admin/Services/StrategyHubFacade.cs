using Apex.Application.Admin;
using Apex.Application.Strategies;

namespace Apex.Admin.Services;

public sealed class StrategyHubFacade : IStrategyHubFacade
{
    private readonly IConfiguration _configuration;
    private readonly IStrategyEvaluationService _strategyEvaluationService;

    public StrategyHubFacade(IConfiguration configuration, IStrategyEvaluationService strategyEvaluationService)
    {
        _configuration = configuration;
        _strategyEvaluationService = strategyEvaluationService;
    }

    public ValueTask<StrategyEvaluationResult> EvaluateAsync(StrategyHubEvaluationInput input, CancellationToken cancellationToken)
    {
        var scorerMode = _configuration.GetValue<string>("AI:Mode") ?? "Mock";
        return _strategyEvaluationService.EvaluateAsync(new StrategyEvaluationRequest(
            input.Bid,
            input.Ask,
            input.Ema20,
            input.Ema50,
            input.Ema200,
            input.BollingerUpper,
            input.BollingerLower,
            input.Support,
            input.Resistance,
            input.FibonacciLevel,
            input.Volatility,
            input.Session,
            input.Rsi,
            input.RiskLocked,
            scorerMode,
            input.ForcedProbability), cancellationToken);
    }
}
