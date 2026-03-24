using System.Text.Json;
using Apex.Application.Admin;
using Apex.Application.Risk;
using Apex.Domain.Risk;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Apex.Admin.Hubs;
using Apex.Admin.Security;

namespace Apex.Admin.Services;

internal sealed class CancelAllAndShutdownExecutor : ICancelAllAndShutdownExecutor
{
    private static readonly JsonSerializerOptions EmergencyAuditJsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim EmergencyAuditSemaphore = new(1, 1);
    private readonly IRiskStateRepository _riskRepository;
    private readonly IKillSwitchAuditRepository _auditRepository;
    private readonly IHubContext<LivePriceHub> _hubContext;
    private readonly IRiskRuntimeState _riskRuntimeState;
    private readonly IPublisher _publisher;
    private readonly ILogger<CancelAllAndShutdownExecutor> _logger;
    private readonly AdminSecurityOptions _securityOptions;
    private readonly IKillSwitchAuditReconciliationMonitor _reconciliationMonitor;

    public CancelAllAndShutdownExecutor(
        IRiskStateRepository riskRepository,
        IKillSwitchAuditRepository auditRepository,
        IHubContext<LivePriceHub> hubContext,
        IRiskRuntimeState riskRuntimeState,
        IPublisher publisher,
        ILogger<CancelAllAndShutdownExecutor> logger,
        IOptions<AdminSecurityOptions> securityOptions,
        IKillSwitchAuditReconciliationMonitor reconciliationMonitor)
    {
        _riskRepository = riskRepository;
        _auditRepository = auditRepository;
        _hubContext = hubContext;
        _riskRuntimeState = riskRuntimeState;
        _publisher = publisher;
        _logger = logger;
        _securityOptions = securityOptions.Value;
        _reconciliationMonitor = reconciliationMonitor;
    }

    public async Task<CancelAllAndShutdownResult> ExecuteAsync(CancelAllAndShutdownCommand command, CancellationToken cancellationToken)
    {
        await _riskRepository.ForceLockAsync(command.ScopeKey, RiskReasonCode.EmergencyLock, cancellationToken);
        var auditPersisted = await TryPersistAuditWithRetriesAsync(command, cancellationToken);
        _reconciliationMonitor.RecordAttempt(auditPersisted);
        await _publisher.Publish(
            new KillSwitchActivatedNotification(
                command.ScopeKey,
                command.RequestedAtUtc,
                command.Actor,
                command.Reason,
                command.CorrelationId,
                auditPersisted),
            cancellationToken);
        await _hubContext.Clients.All.SendAsync(
            "KillSwitchActivated",
            new
            {
                // Backward-compatible field expected by older dashboard listeners.
                requestedAtUtc = command.RequestedAtUtc,
                // New richer shape consumed by /fix audit table listeners.
                timestampUtc = command.RequestedAtUtc,
                actor = command.Actor,
                reason = command.Reason,
                scopeKey = command.ScopeKey,
                correlationId = command.CorrelationId,
                persisted = auditPersisted,
                auditPersisted
            },
            cancellationToken);

        var snapshot = await _riskRepository.GetAsync(command.ScopeKey, cancellationToken);
        if (snapshot.HasValue)
        {
            await _hubContext.Clients.All.SendAsync("RiskStateChanged", snapshot.Value, cancellationToken);
            await _hubContext.Clients.All.SendAsync(
                "RiskDashboardStateChanged",
                new RiskDashboardStateDto(snapshot.Value, _riskRuntimeState.LatestSingleTradeRiskPct ?? 0m),
                cancellationToken);
        }

        return new CancelAllAndShutdownResult(
            true,
            auditPersisted ? command.Reason : "emergency_lock_audit_degraded",
            DateTime.UtcNow,
            auditPersisted);
    }

    private async Task<bool> TryPersistAuditWithRetriesAsync(CancelAllAndShutdownCommand command, CancellationToken cancellationToken)
    {
        var auditEvent = new KillSwitchAuditEvent(
            command.Actor,
            command.ScopeKey,
            command.Reason,
            command.RequestedAtUtc,
            command.CorrelationId);

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await _auditRepository.AppendAsync(auditEvent, cancellationToken);
                return true;
            }
            catch (Exception ex) when (attempt < 3)
            {
                _logger.LogWarning(ex, "Kill-switch audit append attempt {Attempt}/3 failed, retrying.", attempt);
                await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Kill-switch audit persistence failed after 3 attempts. Attempting emergency fallback.");
                if (await TryEmergencyFallbackAsync(auditEvent, cancellationToken))
                {
                    return true;
                }
                _logger.LogError("Kill-switch emergency audit fallback also failed. Operator action required.");
                return false;
            }
        }

        return false;
    }

    private async Task<bool> TryEmergencyFallbackAsync(KillSwitchAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        var acquired = false;
        try
        {
            await EmergencyAuditSemaphore.WaitAsync(cancellationToken);
            acquired = true;
            var basePath = string.IsNullOrWhiteSpace(_securityOptions.KillSwitchAuditPath)
                ? Path.Combine(AppContext.BaseDirectory, "data", "kill-switch-audit.jsonl")
                : _securityOptions.KillSwitchAuditPath;
            var directory = Path.GetDirectoryName(basePath);
            var emergencyPath = Path.Combine(
                string.IsNullOrWhiteSpace(directory) ? AppContext.BaseDirectory : directory,
                "kill-switch-audit-emergency.jsonl");
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
            var payload = JsonSerializer.Serialize(auditEvent, EmergencyAuditJsonOptions) + Environment.NewLine;
            await File.AppendAllTextAsync(emergencyPath, payload, cancellationToken);
            _logger.LogWarning("Kill-switch audit written to emergency path: {Path}", emergencyPath);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Emergency audit fallback write failed.");
            return false;
        }
        finally
        {
            if (acquired)
            {
                EmergencyAuditSemaphore.Release();
            }
        }
    }
}

public sealed record KillSwitchActivatedNotification(
    string ScopeKey,
    DateTime RequestedAtUtc,
    string Actor,
    string Reason,
    string CorrelationId,
    bool AuditPersisted) : INotification;
