namespace Apex.Domain.Risk;

public static class RiskValidator
{
    public static RiskDecision Evaluate(ProposedTrade proposedTrade, AccountRiskSnapshot account)
    {
        if (account.SystemState == RiskSystemState.Locked)
        {
            return new RiskDecision(false, RiskSystemState.Locked, RiskDefaults.NormalMaxRiskPct, RiskReasonCode.SystemLocked);
        }

        var dailyLossThreshold = account.StartingDailyBalance * RiskDefaults.DailyLossLockPct;
        if (account.CumulativeDailyLoss >= dailyLossThreshold)
        {
            return new RiskDecision(false, RiskSystemState.Locked, RiskDefaults.NormalMaxRiskPct, RiskReasonCode.DailyLossLimitReached);
        }

        var inCapitalPreservation = account.SystemState == RiskSystemState.CapitalPreservation
            || account.MonthlyProfit >= account.StartingMonthlyBalance * RiskDefaults.MonthlyProfitPreservationPct;
        var maxRiskPct = inCapitalPreservation
            ? RiskDefaults.CapitalPreservationMaxRiskPct
            : RiskDefaults.NormalMaxRiskPct;
        var nextState = inCapitalPreservation ? RiskSystemState.CapitalPreservation : RiskSystemState.Active;

        var riskDistance = Math.Abs(proposedTrade.EntryPrice - proposedTrade.StopLoss);
        var tradeRisk = riskDistance * proposedTrade.Volume;
        var allowedRisk = account.Equity * maxRiskPct;
        var accepted = tradeRisk <= allowedRisk;

        return new RiskDecision(
            accepted,
            nextState,
            maxRiskPct,
            accepted ? RiskReasonCode.Accepted : RiskReasonCode.RiskPerTradeExceeded);
    }
}
