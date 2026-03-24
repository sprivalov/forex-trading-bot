using Apex.Application.Admin;

namespace Apex.Admin.Services;

public sealed class DemoSeedCoordinator
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IDemoSeedCheckpointStore _checkpointStore;

    public DemoSeedCoordinator(IDemoSeedCheckpointStore checkpointStore)
    {
        _checkpointStore = checkpointStore;
    }

    public async Task<DemoSeedResult> ExecuteAsync(
        string scopeKey,
        Func<DemoSeedState, CancellationToken, Task<DemoSeedResult>> action,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var checkpoint = await _checkpointStore.GetAsync(scopeKey, cancellationToken);
            var state = checkpoint is null ? new DemoSeedState() : DemoSeedState.FromCheckpoint(checkpoint);

            if (state.Completed && state.LastResult is not null)
            {
                return state.LastResult;
            }

            try
            {
                var result = await action(state, cancellationToken);
                state.LastResult = result;
                state.Completed = result.Completed;
                await PersistAsync(scopeKey, state, cancellationToken);
                return result;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var failed = new DemoSeedResult(
                    Completed: false,
                    ScopeKey: scopeKey,
                    TransitionsSeeded: state.RiskTransitionsStepDone ? 5 : 0,
                    AuditPersisted: state.AuditStepDone,
                    DailyBarsSeeded: state.BarsStepDone ? 60 : 0,
                    SimulatorRunProcessedTicks: state.LastResult?.SimulatorRunProcessedTicks ?? 0,
                    SimulatorRunHash: state.LastResult?.SimulatorRunHash ?? string.Empty,
                    Status: "Failed",
                    FailedStep: state.LastAttemptedStep,
                    Message: ex.Message);
                state.LastResult = failed;
                state.Completed = false;
                state.LastError = ex.Message;
                await PersistAsync(scopeKey, state, cancellationToken);
                return failed;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveProgressAsync(string scopeKey, DemoSeedState state, CancellationToken cancellationToken)
        => await PersistAsync(scopeKey, state, cancellationToken);

    private async Task PersistAsync(string scopeKey, DemoSeedState state, CancellationToken cancellationToken)
    {
        var checkpoint = new DemoSeedCheckpoint(
            scopeKey,
            state.SimulatorStepDone,
            state.RiskTransitionsStepDone,
            state.BarsStepDone,
            state.AuditStepDone,
            state.Completed,
            state.LastResult?.Status ?? (state.Completed ? "Completed" : "InProgress"),
            state.LastResult?.FailedStep,
            state.LastResult?.Message ?? state.LastError,
            DateTime.UtcNow);
        await _checkpointStore.SaveAsync(checkpoint, cancellationToken);
    }
}

public sealed class DemoSeedState
{
    public bool SimulatorStepDone { get; set; }
    public bool RiskTransitionsStepDone { get; set; }
    public bool BarsStepDone { get; set; }
    public bool AuditStepDone { get; set; }
    public bool Completed { get; set; }
    public string? LastAttemptedStep { get; set; }
    public string? LastError { get; set; }
    public DemoSeedResult? LastResult { get; set; }

    public static DemoSeedState FromCheckpoint(DemoSeedCheckpoint checkpoint)
        => new()
        {
            SimulatorStepDone = checkpoint.SimulatorStepDone,
            RiskTransitionsStepDone = checkpoint.RiskTransitionsStepDone,
            BarsStepDone = checkpoint.BarsStepDone,
            AuditStepDone = checkpoint.AuditStepDone,
            Completed = checkpoint.Completed,
            LastError = checkpoint.Message,
            LastResult = new DemoSeedResult(
                checkpoint.Completed,
                checkpoint.ScopeKey,
                checkpoint.RiskTransitionsStepDone ? 5 : 0,
                checkpoint.AuditStepDone,
                checkpoint.BarsStepDone ? 60 : 0,
                0,
                string.Empty,
                checkpoint.Status,
                checkpoint.FailedStep,
                checkpoint.Message)
        };
}

public sealed record DemoSeedResult(
    bool Completed,
    string ScopeKey,
    int TransitionsSeeded,
    bool AuditPersisted,
    int DailyBarsSeeded,
    long SimulatorRunProcessedTicks,
    string SimulatorRunHash,
    string Status = "Completed",
    string? FailedStep = null,
    string? Message = null);
