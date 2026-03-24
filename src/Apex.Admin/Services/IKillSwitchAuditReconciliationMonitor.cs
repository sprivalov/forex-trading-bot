namespace Apex.Admin.Services;

public interface IKillSwitchAuditReconciliationMonitor
{
    void RecordAttempt(bool auditPersisted);
    bool HasUnreconciledMismatch { get; }
}
