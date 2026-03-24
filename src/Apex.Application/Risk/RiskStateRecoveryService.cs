namespace Apex.Application.Risk;

public sealed class RiskStateRecoveryService
{
    private readonly IRiskStateRepository _repository;
    private readonly IRiskRuntimeState _runtimeState;

    public RiskStateRecoveryService(IRiskStateRepository repository, IRiskRuntimeState runtimeState)
    {
        _repository = repository;
        _runtimeState = runtimeState;
    }

    public async Task RecoverAsync(string scopeKey, CancellationToken cancellationToken)
    {
        _runtimeState.SetStartupRecoveryStatus("Recovering");
        var snapshot = await _repository.GetAsync(scopeKey, cancellationToken)
            ?? RiskStateFactory.CreateDefault(scopeKey);
        _runtimeState.SetCurrentSnapshot(snapshot);
        _runtimeState.SetStartupRecoveryStatus(
            snapshot.SystemState == Domain.Risk.RiskSystemState.Locked
                ? "RecoveredLocked"
                : "RecoveredReady");
    }
}
