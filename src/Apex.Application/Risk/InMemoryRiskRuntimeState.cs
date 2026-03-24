using Apex.Domain.Risk;

namespace Apex.Application.Risk;

public sealed class InMemoryRiskRuntimeState : IRiskRuntimeState
{
    public RiskStateSnapshot CurrentSnapshot { get; private set; } = RiskStateFactory.CreateDefault("default");

    public bool IsTradingLocked => CurrentSnapshot.SystemState == RiskSystemState.Locked;

    public string StartupRecoveryStatus { get; private set; } = "NotStarted";

    public decimal? LatestSingleTradeRiskPct { get; private set; }

    public void SetCurrentSnapshot(RiskStateSnapshot snapshot)
    {
        CurrentSnapshot = snapshot;
    }

    public void SetStartupRecoveryStatus(string status)
    {
        StartupRecoveryStatus = status;
    }

    public void SetLatestSingleTradeRiskPct(decimal? riskPct)
    {
        LatestSingleTradeRiskPct = riskPct;
    }
}
