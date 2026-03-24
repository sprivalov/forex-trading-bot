using MediatR;

namespace Apex.Application.Admin;

public sealed record CancelAllAndShutdownCommand(
    string ScopeKey,
    string Actor,
    string Reason,
    string CorrelationId,
    DateTime RequestedAtUtc) : IRequest<CancelAllAndShutdownResult>;

public sealed record CancelAllAndShutdownResult(
    bool Accepted,
    string ReasonCode,
    DateTime ProcessedAtUtc,
    bool AuditPersisted = false);

public interface ICancelAllAndShutdownExecutor
{
    Task<CancelAllAndShutdownResult> ExecuteAsync(CancelAllAndShutdownCommand command, CancellationToken cancellationToken);
}

public sealed record KillSwitchAuditEvent(
    string Actor,
    string ScopeKey,
    string Reason,
    DateTime TimestampUtc,
    string CorrelationId);

public sealed record KillSwitchAuditTrailEntry(
    DateTime TimestampUtc,
    string Actor,
    string Reason,
    string ScopeKey,
    string CorrelationId,
    bool Persisted);

public interface IKillSwitchAuditRepository
{
    Task AppendAsync(KillSwitchAuditEvent auditEvent, CancellationToken cancellationToken);
    Task<IReadOnlyList<KillSwitchAuditTrailEntry>> ListRecentAsync(int count, CancellationToken cancellationToken);
}

public sealed class CancelAllAndShutdownHandler : IRequestHandler<CancelAllAndShutdownCommand, CancelAllAndShutdownResult>
{
    private readonly ICancelAllAndShutdownExecutor _executor;

    public CancelAllAndShutdownHandler(ICancelAllAndShutdownExecutor executor)
    {
        _executor = executor;
    }

    public Task<CancelAllAndShutdownResult> Handle(CancelAllAndShutdownCommand request, CancellationToken cancellationToken)
        => _executor.ExecuteAsync(request, cancellationToken);
}
