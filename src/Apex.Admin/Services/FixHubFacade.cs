using Apex.Application.Admin;
using Apex.Application.Shutdown;
using Apex.Admin.Security;
using Apex.Contracts.Configuration;
using MediatR;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Services;

public sealed class FixHubFacade : IFixHubFacade
{
    private readonly ISender _sender;
    private readonly AdminSecurityOptions _securityOptions;
    private readonly IKillSwitchAuditRepository _auditRepository;
    private readonly IFixSessionManager _fixSessionManager;
    private readonly FixGatewayOptions _fixGatewayOptions;
    private readonly FixSessionStatusFactory _fixSessionStatusFactory;

    public FixHubFacade(
        ISender sender,
        IOptions<AdminSecurityOptions> securityOptions,
        IKillSwitchAuditRepository auditRepository,
        IFixSessionManager fixSessionManager,
        IOptions<FixGatewayOptions> fixGatewayOptions,
        FixSessionStatusFactory fixSessionStatusFactory)
    {
        _sender = sender;
        _securityOptions = securityOptions.Value;
        _auditRepository = auditRepository;
        _fixSessionManager = fixSessionManager;
        _fixGatewayOptions = fixGatewayOptions.Value;
        _fixSessionStatusFactory = fixSessionStatusFactory;
    }

    public Task<CancelAllAndShutdownResult> TriggerKillSwitchAsync(string actor, string reason, string correlationId, CancellationToken cancellationToken)
        => _sender.Send(new CancelAllAndShutdownCommand(
            _securityOptions.DefaultScopeKey,
            actor,
            reason,
            correlationId,
            DateTime.UtcNow), cancellationToken);

    public async Task<FixKillSwitchActivationData> TriggerKillSwitchWithDetailsAsync(string actor, string reason, string correlationId, CancellationToken cancellationToken)
    {
        var result = await TriggerKillSwitchAsync(actor, reason, correlationId, cancellationToken);
        return new FixKillSwitchActivationData(_securityOptions.DefaultScopeKey, correlationId, result.AuditPersisted, result.ProcessedAtUtc);
    }

    public Task<IReadOnlyList<KillSwitchAuditTrailEntry>> GetKillSwitchAuditTrailAsync(int count, CancellationToken cancellationToken)
        => _auditRepository.ListRecentAsync(count, cancellationToken);

    public FixSessionStatusData GetFixSessionStatus()
    {
        var status = _fixSessionStatusFactory.Build(_fixSessionManager, _fixGatewayOptions);
        return new FixSessionStatusData(
            status.ConnectionState,
            status.ModeLabel,
            status.SenderCompId,
            status.TargetCompId,
            status.IsNullTradingGateway,
            new FixConfigurationData(
                status.Config.TlsEnabled,
                status.Config.ConfigPath,
                status.Config.ProductionMode,
                status.Config.MaxReconnectAttempts,
                status.Config.BackoffPolicy),
            new FixConnectionHealthData(
                status.Health.LastHeartbeatUtc,
                status.Health.SequenceIn,
                status.Health.SequenceOut,
                status.Health.Uptime,
                status.Health.DemoInfo,
                status.Health.ReconnectAttempts,
                status.Health.TradeCircuitOpen,
                status.Health.DroppedExecutionEvents));
    }
}
