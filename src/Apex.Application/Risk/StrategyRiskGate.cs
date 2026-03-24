using Apex.Application.MarketData;
using Apex.Application.Strategies;
using Apex.Domain.Risk;
using Apex.Domain.Strategies;

namespace Apex.Application.Risk;

public readonly record struct RiskGateDecision(bool IsAllowed, string Reason);

public interface IStrategyRiskGate
{
    ValueTask<RiskGateDecision> EvaluateAsync(ResolvedSignal signal, TickData tick, CancellationToken cancellationToken);
}

public sealed class SentinelRiskGate(IRiskRuntimeState runtimeState) : IStrategyRiskGate
{
    public ValueTask<RiskGateDecision> EvaluateAsync(ResolvedSignal signal, TickData tick, CancellationToken cancellationToken)
    {
        if (runtimeState.IsTradingLocked)
        {
            return ValueTask.FromResult(new RiskGateDecision(false, "system_locked"));
        }

        var direction = signal.Direction;
        var entryPrice = direction == SignalDirection.Buy ? tick.Ask : tick.Bid;
        var stopLoss = direction == SignalDirection.Buy
            ? tick.Bid - (tick.Ask - tick.Bid)
            : tick.Ask + (tick.Ask - tick.Bid);

        var decision = RiskValidator.Evaluate(
            new ProposedTrade(entryPrice, stopLoss, 1000m),
            new AccountRiskSnapshot(
                runtimeState.CurrentSnapshot.StartingDailyBalance,
                runtimeState.CurrentSnapshot.DailyLoss,
                runtimeState.CurrentSnapshot.StartingDailyBalance,
                runtimeState.CurrentSnapshot.MonthlyProfit,
                runtimeState.CurrentSnapshot.StartingMonthlyBalance,
                runtimeState.CurrentSnapshot.SystemState));

        return ValueTask.FromResult(new RiskGateDecision(decision.IsAccepted, decision.ReasonCode.ToString()));
    }
}
