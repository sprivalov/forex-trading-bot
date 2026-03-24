using Apex.Application.Admin;
using Apex.Application.MarketData;
using Apex.Admin.Services;
using Apex.Admin.Security;
using Apex.Admin.Testing;
using Apex.Domain.MarketData;
using Apex.Domain.Risk;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Hubs;

public sealed class LivePriceHub : Hub
{
    private readonly IStrategyHubFacade _strategyHubFacade;
    private readonly IMarketDataHubFacade _marketDataHubFacade;
    private readonly IFixHubFacade _fixHubFacade;
    private readonly ISimulatorHubFacade _simulatorHubFacade;
    private readonly IRiskHubFacade _riskHubFacade;
    private readonly AdminTelemetryService _telemetry;
    private readonly AdminHubQueryLimitsOptions _queryLimits;

    public LivePriceHub(
        IStrategyHubFacade strategyHubFacade,
        IMarketDataHubFacade marketDataHubFacade,
        IFixHubFacade fixHubFacade,
        ISimulatorHubFacade simulatorHubFacade,
        IRiskHubFacade riskHubFacade,
        AdminTelemetryService telemetry,
        IOptions<AdminHubQueryLimitsOptions>? queryLimits = null)
    {
        _strategyHubFacade = strategyHubFacade;
        _marketDataHubFacade = marketDataHubFacade;
        _fixHubFacade = fixHubFacade;
        _simulatorHubFacade = simulatorHubFacade;
        _riskHubFacade = riskHubFacade;
        _telemetry = telemetry;
        _queryLimits = queryLimits?.Value ?? new AdminHubQueryLimitsOptions();
    }

    public async Task<StrategyEvaluateResponse> EvaluateStrategy(StrategyEvaluateRequest request)
    {
        var result = await _strategyHubFacade.EvaluateAsync(new StrategyHubEvaluationInput(
            request.Bid,
            request.Ask,
            request.Ema20,
            request.Ema50,
            request.Ema200,
            request.BollingerUpper,
            request.BollingerLower,
            request.Support,
            request.Resistance,
            request.FibonacciLevel,
            request.Volatility,
            request.Session,
            request.Rsi,
            request.RiskLocked,
            request.ForcedProbability), Context.ConnectionAborted);
        var moduleSignals = result.ModuleSignals
            .Select(signal => new StrategyModuleSignalResponse(signal.Module, signal.Priority, signal.Direction, signal.SourceLabel))
            .ToList();
        return new StrategyEvaluateResponse(
            result.ResolvedDirection,
            result.Source,
            result.Probability,
            result.PassedConfidence,
            result.PassedRisk,
            result.FinalStatus,
            result.ScorerMode,
            moduleSignals);
    }

    public Task<MarketDataPersistenceModeResponse> GetMarketDataPersistenceMode()
        => Task.FromResult(new MarketDataPersistenceModeResponse(_marketDataHubFacade.GetPersistenceMode()));

    public async Task<IReadOnlyList<MarketDataCheckpointRow>> GetMarketDataCheckpoints()
    {
        var rows = await _marketDataHubFacade.GetCheckpointsAsync(Context.ConnectionAborted);
        return rows.Select(x => new MarketDataCheckpointRow(x.Symbol, x.Source, x.Timeframe, x.WatermarkUtc)).ToArray();
    }

    public async Task<MarketDataDukascopyIngestResponse> IngestMarketData(MarketDataDukascopyIngestRequest request)
    {
        var result = await _marketDataHubFacade.IngestAsync(new MarketDataIngestInput(request.Symbol, request.StartUtc, request.EndUtc), Context.ConnectionAborted);
        return new MarketDataDukascopyIngestResponse(result.TickRecords, result.CheckpointUtc, result.DownloadAttempts);
    }

    public async Task<MarketDataDatasetBuildResponse> BuildMarketDataDataset(MarketDataDatasetBuildRequest request)
    {
        var result = await _marketDataHubFacade.BuildDatasetAsync(new MarketDataDatasetInput(
            request.Symbol,
            request.InSampleStartUtc,
            request.InSampleEndUtc,
            request.OutOfSampleStartUtc,
            request.OutOfSampleEndUtc,
            request.AdjustmentPolicyVersion,
            request.ValidationThreshold), Context.ConnectionAborted);
        return new MarketDataDatasetBuildResponse(
            result.Symbol,
            result.AdjustmentPolicyVersion,
            result.SourceProvenance,
            result.SecondaryValidationPassed,
            result.AnomalyCount,
            result.DatasetHash,
            result.Anomalies.Select(MapAnomaly).ToArray());
    }

    public async Task<IReadOnlyList<MarketDataDailyBarRow>> GetLatestDailyBars(string symbol, int? limit = null)
    {
        var effectiveLimit = limit ?? _queryLimits.DailyBarsLimitDefault;
        var rows = await _marketDataHubFacade.GetLatestDailyBarsAsync(symbol, effectiveLimit, Context.ConnectionAborted);
        return rows
            .OrderByDescending(x => x.TimestampUtc)
            .Select(x => new MarketDataDailyBarRow(
                x.TimestampUtc,
                x.Open,
                x.High,
                x.Low,
                x.Close,
                x.Volume,
                x.IsAdjusted ? MarketDataSource.Secondary.ToString() : MarketDataSource.Primary.ToString()))
            .ToArray();
    }

    public async Task<SimulatorRunResponse> RunSimulator(SimulatorRunRequest request)
    {
        var result = await _simulatorHubFacade.RunAsync(new SimulatorHubRunInput(
            request.TickCount,
            request.Atr,
            request.HighVolatilityAtrThreshold,
            request.HighVolatilityMultiplier,
            request.Headless), Context.ConnectionAborted);
        return new SimulatorRunResponse(
            result.RequestedTicks,
            result.ProcessedTicks,
            result.ArtifactPath,
            result.OutputHash,
            result.TicksPerSecond,
            result.Mode);
    }

    public Task<IReadOnlyList<SimulatorRunHistoryDto>> GetSimulatorRunHistory(int? count = null)
        => Task.FromResult(_simulatorHubFacade.GetRunHistory(count ?? 10));

    public async Task TriggerKillSwitch()
    {
        if (!(Context.User?.Identity?.IsAuthenticated ?? false))
            throw new HubException("Unauthorized kill switch request.");

        var user = Context.User?.Identity?.Name;
        var result = await _fixHubFacade.TriggerKillSwitchAsync(
            string.IsNullOrWhiteSpace(user) ? "admin" : user,
            "emergency_lock",
            Guid.NewGuid().ToString("N"),
            Context.ConnectionAborted);
        await Clients.Caller.SendAsync("KillSwitchResult", result);
    }

    public async Task<FixKillSwitchActivationResponse> TriggerKillSwitchWithDetails(FixKillSwitchRequest request)
    {
        if (!(Context.User?.Identity?.IsAuthenticated ?? false))
            throw new HubException("Unauthorized kill switch request.");

        var user = Context.User?.Identity?.Name;
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "emergency_lock" : request.Reason.Trim();
        var correlationId = string.IsNullOrWhiteSpace(request.CorrelationId) ? Guid.NewGuid().ToString("N") : request.CorrelationId.Trim();
        var result = await _fixHubFacade.TriggerKillSwitchWithDetailsAsync(
            string.IsNullOrWhiteSpace(user) ? "admin" : user,
            reason,
            correlationId,
            Context.ConnectionAborted);
        return new FixKillSwitchActivationResponse(
            result.ScopeKey,
            result.CorrelationId,
            result.AuditPersisted,
            result.TimestampUtc);
    }

    public async Task<IReadOnlyList<KillSwitchAuditTrailEntry>> GetKillSwitchAuditTrail(int? count = null)
        => await _fixHubFacade.GetKillSwitchAuditTrailAsync(count ?? _queryLimits.KillSwitchAuditCountDefault, Context.ConnectionAborted);

    public Task<FixSessionStatusDto> GetFixSessionStatus()
    {
        var status = _fixHubFacade.GetFixSessionStatus();
        return Task.FromResult(new FixSessionStatusDto(
            status.ConnectionState,
            status.ModeLabel,
            status.SenderCompId,
            status.TargetCompId,
            status.IsNullTradingGateway,
            new FixConfigurationSummaryResponse(
                status.Config.TlsEnabled,
                status.Config.ConfigPath,
                status.Config.ProductionMode,
                status.Config.MaxReconnectAttempts,
                status.Config.BackoffPolicy),
            new FixConnectionHealthResponse(
                status.Health.LastHeartbeatUtc,
                status.Health.SequenceIn,
                status.Health.SequenceOut,
                status.Health.Uptime,
                status.Health.DemoInfo,
                status.Health.ReconnectAttempts,
                status.Health.TradeCircuitOpen,
                status.Health.DroppedExecutionEvents)));
    }

    public async Task<FixSessionSnapshotResponse> GetFixSessionSnapshot()
    {
        var status = await GetFixSessionStatus();
        return new FixSessionSnapshotResponse(
            status.ConnectionState,
            status.ModeLabel,
            status.SenderCompId,
            status.TargetCompId,
            status.IsNullTradingGateway,
            status.Config,
            status.Health);
    }

    public Task<TradeTelemetryUpdate> GetTelemetrySnapshot()
        => Task.FromResult(_telemetry.Snapshot());

    public async Task<RiskStateSnapshot?> GetRiskState(string? _)
        => await _riskHubFacade.GetRiskStateAsync(Context.ConnectionAborted);

    public async Task<RiskDashboardStateDto?> GetRiskDashboardState(string? _)
    {
        var snapshot = await GetRiskState(null);
        return snapshot.HasValue ? new RiskDashboardStateDto(snapshot.Value, _riskHubFacade.GetLatestSingleTradeRiskPercent()) : null;
    }

    public async Task<IReadOnlyList<RiskStateTransitionEvent>> GetRiskTransitionHistory(string? _, int? count = null)
        => await _riskHubFacade.GetRiskTransitionHistoryAsync(count ?? _queryLimits.RiskTransitionHistoryCountDefault, Context.ConnectionAborted);

    public async Task<RecoveryResultDto> TriggerRecovery(string? _)
    {
        var result = await _riskHubFacade.TriggerRecoveryAsync(Context.ConnectionAborted);
        return new RecoveryResultDto(result.StartupRecoveryStatus, result.SystemState, result.IsTradingLocked, result.ScopeKey);
    }

    private static MarketDataAnomalyRow MapAnomaly(DataAnomalyEvent anomaly)
    {
        var baseline = anomaly.PrimaryClose == 0m ? 1m : anomaly.PrimaryClose;
        var divergencePercent = decimal.Round((anomaly.Delta / baseline) * 100m, 6);
        return new MarketDataAnomalyRow(
            anomaly.DateUtc.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            anomaly.Symbol.Value,
            "DailyCloseDivergence",
            anomaly.PrimaryClose,
            anomaly.SecondaryClose,
            divergencePercent);
    }
}

public sealed record RecoveryResultDto(string StartupRecoveryStatus, RiskSystemState SystemState, bool IsTradingLocked, string ScopeKey);
public sealed record RiskDashboardStateDto(RiskStateSnapshot Snapshot, decimal SingleTradeRiskPercent);
public sealed record FixKillSwitchRequest(string? Reason, string? CorrelationId);
public sealed record FixKillSwitchActivationResponse(string ScopeKey, string CorrelationId, bool AuditPersisted, DateTime TimestampUtc);
public sealed record FixConnectionHealthResponse(
    DateTime? LastHeartbeatUtc,
    int? SequenceIn,
    int? SequenceOut,
    TimeSpan? Uptime,
    string? DemoInfo,
    int ReconnectAttempts,
    bool TradeCircuitOpen,
    int DroppedExecutionEvents);
public sealed record FixConfigurationSummaryResponse(
    bool TlsEnabled,
    string ConfigPath,
    bool ProductionMode,
    int MaxReconnectAttempts,
    string BackoffPolicy);
public sealed record FixSessionSnapshotResponse(
    string ConnectionState,
    string ModeLabel,
    string SenderCompId,
    string TargetCompId,
    bool IsNullTradingGateway,
    FixConfigurationSummaryResponse Config,
    FixConnectionHealthResponse Health);
public sealed record FixSessionStatusDto(
    string ConnectionState,
    string ModeLabel,
    string SenderCompId,
    string TargetCompId,
    bool IsNullTradingGateway,
    FixConfigurationSummaryResponse Config,
    FixConnectionHealthResponse Health);
