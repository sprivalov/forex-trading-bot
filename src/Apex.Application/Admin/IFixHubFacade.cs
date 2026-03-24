using Apex.Application.Shutdown;

namespace Apex.Application.Admin;

public interface IFixHubFacade
{
    Task<CancelAllAndShutdownResult> TriggerKillSwitchAsync(string actor, string reason, string correlationId, CancellationToken cancellationToken);
    Task<FixKillSwitchActivationData> TriggerKillSwitchWithDetailsAsync(string actor, string reason, string correlationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<KillSwitchAuditTrailEntry>> GetKillSwitchAuditTrailAsync(int count, CancellationToken cancellationToken);
    FixSessionStatusData GetFixSessionStatus();
}

public sealed record FixKillSwitchActivationData(string ScopeKey, string CorrelationId, bool AuditPersisted, DateTime TimestampUtc);

public sealed record FixSessionStatusData(
    string ConnectionState,
    string ModeLabel,
    string SenderCompId,
    string TargetCompId,
    bool IsNullTradingGateway,
    FixConfigurationData Config,
    FixConnectionHealthData Health);

public sealed record FixConnectionHealthData(
    DateTime? LastHeartbeatUtc,
    int? SequenceIn,
    int? SequenceOut,
    TimeSpan? Uptime,
    string? DemoInfo,
    int ReconnectAttempts,
    bool TradeCircuitOpen,
    int DroppedExecutionEvents);

public sealed record FixConfigurationData(
    bool TlsEnabled,
    string ConfigPath,
    bool ProductionMode,
    int MaxReconnectAttempts,
    string BackoffPolicy);
