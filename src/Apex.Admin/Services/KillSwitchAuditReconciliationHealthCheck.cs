using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Apex.Admin.Services;

public sealed class KillSwitchAuditReconciliationHealthCheck : IHealthCheck
{
    private readonly IKillSwitchAuditReconciliationMonitor _monitor;

    public KillSwitchAuditReconciliationHealthCheck(IKillSwitchAuditReconciliationMonitor monitor)
    {
        _monitor = monitor;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (_monitor.HasUnreconciledMismatch)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(
                "Kill-switch lock was activated without a persisted audit record. Manual reconciliation required."));
        }

        return Task.FromResult(HealthCheckResult.Healthy("Kill-switch lock/audit reconciliation is healthy."));
    }
}
