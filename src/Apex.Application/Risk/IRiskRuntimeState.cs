using Apex.Domain.Risk;

namespace Apex.Application.Risk;

public interface IRiskRuntimeState
{
    RiskStateSnapshot CurrentSnapshot { get; }

    bool IsTradingLocked { get; }

    string StartupRecoveryStatus { get; }

    decimal? LatestSingleTradeRiskPct { get; }

    void SetCurrentSnapshot(RiskStateSnapshot snapshot);

    void SetStartupRecoveryStatus(string status);

    void SetLatestSingleTradeRiskPct(decimal? riskPct);
}
