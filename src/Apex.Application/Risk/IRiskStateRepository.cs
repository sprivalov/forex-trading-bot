using Apex.Domain.Risk;

namespace Apex.Application.Risk;

public interface IRiskStateRepository
{
    ValueTask<RiskStateSnapshot?> GetAsync(string scopeKey, CancellationToken cancellationToken);

    ValueTask<bool> TryTransitionAsync(
        string scopeKey,
        long expectedVersion,
        RiskStateTransitionCommand transitionCommand,
        CancellationToken cancellationToken);

    ValueTask ForceLockAsync(string scopeKey, RiskReasonCode reasonCode, CancellationToken cancellationToken);

    ValueTask<IReadOnlyList<RiskStateTransitionEvent>> GetTransitionHistoryAsync(
        string scopeKey,
        int count,
        CancellationToken cancellationToken);
}
