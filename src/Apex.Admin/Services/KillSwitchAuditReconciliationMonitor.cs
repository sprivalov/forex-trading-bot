using System.Diagnostics.Metrics;
using System.Threading;

namespace Apex.Admin.Services;

public sealed class KillSwitchAuditReconciliationMonitor : IKillSwitchAuditReconciliationMonitor
{
    private readonly Counter<long> _mismatchCounter;
    private int _hasUnreconciledMismatch;

    public KillSwitchAuditReconciliationMonitor(Meter meter)
    {
        _mismatchCounter = meter.CreateCounter<long>("kill_switch.audit_mismatch.count");
    }

    public bool HasUnreconciledMismatch => Volatile.Read(ref _hasUnreconciledMismatch) == 1;

    public void RecordAttempt(bool auditPersisted)
    {
        if (auditPersisted)
        {
            return;
        }

        Volatile.Write(ref _hasUnreconciledMismatch, 1);
        _mismatchCounter.Add(1);
    }
}
