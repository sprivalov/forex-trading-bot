using Apex.Application.Admin;
using Apex.Application.Risk;
using Apex.Domain.Risk;
using Apex.Admin.Hubs;
using Apex.Admin.Security;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Services;

public sealed class RiskHubFacade : IRiskHubFacade
{
    private readonly IRiskStateRepository _riskRepository;
    private readonly RiskStateRecoveryService _recoveryService;
    private readonly IRiskRuntimeState _riskRuntimeState;
    private readonly IHubContext<LivePriceHub> _hubContext;
    private readonly AdminSecurityOptions _securityOptions;

    public RiskHubFacade(
        IRiskStateRepository riskRepository,
        RiskStateRecoveryService recoveryService,
        IRiskRuntimeState riskRuntimeState,
        IHubContext<LivePriceHub> hubContext,
        IOptions<AdminSecurityOptions> securityOptions)
    {
        _riskRepository = riskRepository;
        _recoveryService = recoveryService;
        _riskRuntimeState = riskRuntimeState;
        _hubContext = hubContext;
        _securityOptions = securityOptions.Value;
    }

    public Task<RiskStateSnapshot?> GetRiskStateAsync(CancellationToken cancellationToken)
        => _riskRepository.GetAsync(_securityOptions.DefaultScopeKey, cancellationToken).AsTask();

    public async Task<IReadOnlyList<RiskStateTransitionEvent>> GetRiskTransitionHistoryAsync(int count, CancellationToken cancellationToken)
    {
        var history = await _riskRepository.GetTransitionHistoryAsync(
            _securityOptions.DefaultScopeKey,
            Math.Max(1, Math.Min(count, 50)),
            cancellationToken);
        return history.OrderByDescending(x => x.CreatedAtUtc).ToList();
    }

    public async Task<RiskRecoveryResult> TriggerRecoveryAsync(CancellationToken cancellationToken)
    {
        var key = _securityOptions.DefaultScopeKey;
        await _recoveryService.RecoverAsync(key, cancellationToken);
        var snapshot = await _riskRepository.GetAsync(key, cancellationToken);
        if (snapshot.HasValue)
        {
            await _hubContext.Clients.All.SendAsync("RiskStateChanged", snapshot.Value, cancellationToken);
            await _hubContext.Clients.All.SendAsync(
                "RiskDashboardStateChanged",
                new RiskDashboardStateDto(snapshot.Value, _riskRuntimeState.LatestSingleTradeRiskPct ?? 0m),
                cancellationToken);
        }

        return new RiskRecoveryResult(
            NormalizeRecoveryStatus(_riskRuntimeState.StartupRecoveryStatus),
            _riskRuntimeState.CurrentSnapshot.SystemState,
            _riskRuntimeState.IsTradingLocked,
            _riskRuntimeState.CurrentSnapshot.ScopeKey);
    }

    public decimal GetLatestSingleTradeRiskPercent()
        => _riskRuntimeState.LatestSingleTradeRiskPct ?? 0m;

    private static string NormalizeRecoveryStatus(string status)
        => status switch
        {
            "RecoveredReady" or "RecoveredLocked" => "Recovered",
            "NotStarted" => "NotNeeded",
            "Recovering" => "Recovering",
            _ => "Failed"
        };
}
