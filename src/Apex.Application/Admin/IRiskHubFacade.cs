using Apex.Domain.Risk;

namespace Apex.Application.Admin;

public interface IRiskHubFacade
{
    Task<RiskStateSnapshot?> GetRiskStateAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<RiskStateTransitionEvent>> GetRiskTransitionHistoryAsync(int count, CancellationToken cancellationToken);
    Task<RiskRecoveryResult> TriggerRecoveryAsync(CancellationToken cancellationToken);
    decimal GetLatestSingleTradeRiskPercent();
}

public sealed record RiskRecoveryResult(
    string StartupRecoveryStatus,
    RiskSystemState SystemState,
    bool IsTradingLocked,
    string ScopeKey);
