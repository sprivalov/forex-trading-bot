namespace Apex.Application.Admin;

public interface IDemoSeedCheckpointStore
{
    Task<DemoSeedCheckpoint?> GetAsync(string scopeKey, CancellationToken cancellationToken);
    Task SaveAsync(DemoSeedCheckpoint checkpoint, CancellationToken cancellationToken);
}

public sealed record DemoSeedCheckpoint(
    string ScopeKey,
    bool SimulatorStepDone,
    bool RiskTransitionsStepDone,
    bool BarsStepDone,
    bool AuditStepDone,
    bool Completed,
    string Status,
    string? FailedStep,
    string? Message,
    DateTime UpdatedAtUtc);
