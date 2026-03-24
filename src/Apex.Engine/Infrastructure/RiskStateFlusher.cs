using Apex.Application.Shutdown;
using Apex.Application.Risk;
using Apex.Domain.Risk;
using Microsoft.Extensions.Logging;

namespace Apex.Engine.Infrastructure;

internal sealed class RiskStateFlusher : IRiskStateFlusher
{
    private readonly IRiskRuntimeState _runtimeState;
    private readonly IRiskStateRepository _repository;
    private readonly ILogger<RiskStateFlusher> _logger;

    public RiskStateFlusher(
        IRiskRuntimeState runtimeState,
        IRiskStateRepository repository,
        ILogger<RiskStateFlusher> logger)
    {
        _runtimeState = runtimeState;
        _repository = repository;
        _logger = logger;
    }

    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        var snapshot = _runtimeState.CurrentSnapshot;
        var nextSnapshot = snapshot with
        {
            Version = snapshot.Version + 1,
            UpdatedAtUtc = DateTime.UtcNow
        };
        var transitionEvent = new RiskStateTransitionEvent(
            EventId: Guid.NewGuid().ToString("N"),
            ScopeKey: nextSnapshot.ScopeKey,
            FromState: snapshot.SystemState,
            ToState: nextSnapshot.SystemState,
            ReasonCode: snapshot.LockReason ?? RiskReasonCode.Accepted,
            InputHash: RiskTransitionHashBuilder.Compute(nextSnapshot, snapshot.LockReason ?? RiskReasonCode.Accepted),
            CreatedAtUtc: DateTime.UtcNow);
        var command = new RiskStateTransitionCommand(nextSnapshot, transitionEvent);
        var transitioned = await _repository.TryTransitionAsync(
            snapshot.ScopeKey,
            snapshot.Version,
            command,
            cancellationToken);
        if (transitioned)
        {
            _runtimeState.SetCurrentSnapshot(nextSnapshot);
            return;
        }

        _logger.LogWarning(
            "Risk snapshot flush CAS conflict for scope {ScopeKey} at version {Version}.",
            snapshot.ScopeKey,
            snapshot.Version);

        var refreshed = await _repository.GetAsync(snapshot.ScopeKey, cancellationToken);
        if (refreshed is null)
        {
            _logger.LogError("Risk snapshot flush retry failed: scope {ScopeKey} not found after CAS conflict.", snapshot.ScopeKey);
            return;
        }

        var retrySnapshot = refreshed.Value with
        {
            Version = refreshed.Value.Version + 1,
            UpdatedAtUtc = DateTime.UtcNow
        };
        var retryReason = retrySnapshot.LockReason ?? RiskReasonCode.Accepted;
        var retryEvent = new RiskStateTransitionEvent(
            EventId: Guid.NewGuid().ToString("N"),
            ScopeKey: retrySnapshot.ScopeKey,
            FromState: refreshed.Value.SystemState,
            ToState: retrySnapshot.SystemState,
            ReasonCode: retryReason,
            InputHash: RiskTransitionHashBuilder.Compute(retrySnapshot, retryReason),
            CreatedAtUtc: DateTime.UtcNow);
        var retried = await _repository.TryTransitionAsync(
            retrySnapshot.ScopeKey,
            refreshed.Value.Version,
            new RiskStateTransitionCommand(retrySnapshot, retryEvent),
            cancellationToken);
        if (retried)
        {
            _runtimeState.SetCurrentSnapshot(retrySnapshot);
        }
        else
        {
            _logger.LogError(
                "Risk snapshot flush retry failed due to repeated CAS conflict for scope {ScopeKey}.",
                retrySnapshot.ScopeKey);
        }
    }
}
