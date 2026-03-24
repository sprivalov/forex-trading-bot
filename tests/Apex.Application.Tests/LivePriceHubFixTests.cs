using Apex.Application.Admin;
using Apex.Application.Risk;
using Apex.Admin.Hubs;
using Apex.Admin.Security;
using Apex.Admin.Services;
using Apex.Contracts.Configuration;
using Apex.Infrastructure.Fix;
using Apex.Domain.Risk;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Apex.Application.Tests;

public sealed class LivePriceHubFixTests
{
    [Fact]
    public async Task GetKillSwitchAuditTrail_ReturnsNewestFirst()
    {
        var repo = new FakeAuditRepository(
        [
            new KillSwitchAuditTrailEntry(new DateTime(2026, 3, 24, 10, 0, 0, DateTimeKind.Utc), "a", "r1", "acct:demo", "c1", true),
            new KillSwitchAuditTrailEntry(new DateTime(2026, 3, 24, 10, 1, 0, DateTimeKind.Utc), "b", "r2", "acct:demo", "c2", true)
        ]);
        var hub = CreateHub(repo);

        var rows = await hub.GetKillSwitchAuditTrail(10);

        Assert.Equal(2, rows.Count);
        Assert.Equal("c2", rows[0].CorrelationId);
        Assert.Equal("c1", rows[1].CorrelationId);
    }

    [Fact]
    public async Task GetKillSwitchAuditTrail_UsesConfiguredDefaultCount_WhenMissingArgument()
    {
        var repo = new FakeAuditRepository([]);
        var hub = CreateHub(
            repo,
            queryLimits: new AdminHubQueryLimitsOptions
            {
                KillSwitchAuditCountDefault = 77,
                DailyBarsLimitDefault = 20,
                RiskTransitionHistoryCountDefault = 50
            });

        _ = await hub.GetKillSwitchAuditTrail();

        Assert.Equal(77, repo.LastRequestedCount);
    }

    [Fact]
    public async Task GetFixSessionSnapshot_DemoMode_ReportsDisconnected()
    {
        var hub = CreateHub(new FakeAuditRepository([]));

        var snapshot = await hub.GetFixSessionSnapshot();

        Assert.Equal("Demo Mode", snapshot.ModeLabel);
        Assert.Equal("Disconnected", snapshot.ConnectionState);
        Assert.True(snapshot.IsNullTradingGateway);
        Assert.NotNull(snapshot.Health.DemoInfo);
    }

    [Fact]
    public async Task GetFixSessionStatus_RedactsSensitiveFixMetadata()
    {
        var senderEnv = "FIX_TEST_SENDER";
        var targetEnv = "FIX_TEST_TARGET";
        Environment.SetEnvironmentVariable(senderEnv, "SENDER-12345");
        Environment.SetEnvironmentVariable(targetEnv, "TARGET-98765");
        try
        {
            var hub = CreateHub(
                new FakeAuditRepository([]),
                new FixGatewayOptions
                {
                    DemoMode = false,
                    TradeConfigPath = "/very/secret/fix.cfg",
                    RequireTlsTransport = true,
                    ProductionMode = true,
                    SenderCompIdSecretEnvVar = senderEnv,
                    TargetCompIdSecretEnvVar = targetEnv
                });

            var status = await hub.GetFixSessionStatus();

            Assert.NotEqual("/very/secret/fix.cfg", status.Config.ConfigPath);
            Assert.DoesNotContain("secret", status.Config.ConfigPath, StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual("SENDER-12345", status.SenderCompId);
            Assert.NotEqual("TARGET-98765", status.TargetCompId);
        }
        finally
        {
            Environment.SetEnvironmentVariable(senderEnv, null);
            Environment.SetEnvironmentVariable(targetEnv, null);
        }
    }

    [Fact]
    public async Task GetRiskState_UsesConnectionAbortedToken()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var hub = CreateHub(
            new FakeAuditRepository([]),
            fixOptions: null,
            riskRepository: new CanceledRiskRepository(),
            connectionAborted: cts.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => hub.GetRiskState(null));
    }

    private static LivePriceHub CreateHub(
        IKillSwitchAuditRepository repo,
        FixGatewayOptions? fixOptions = null,
        IRiskStateRepository? riskRepository = null,
        AdminHubQueryLimitsOptions? queryLimits = null,
        CancellationToken connectionAborted = default)
    {
        var statusFactory = new FixSessionStatusFactory(new FakeFixIdentityProvider());
        var fixFacade = new FixHubFacade(
            sender: null!,
            securityOptions: Options.Create(new AdminSecurityOptions { ApiKey = "test", DefaultScopeKey = "acct:demo" }),
            auditRepository: repo,
            fixSessionManager: new NullFixSessionManager(),
            fixGatewayOptions: Options.Create(fixOptions ?? new FixGatewayOptions { DemoMode = true, TradeConfigPath = "N/A", RequireTlsTransport = false, ProductionMode = false }),
            fixSessionStatusFactory: statusFactory);
        var riskFacade = new RiskHubFacade(
            riskRepository: riskRepository ?? new NoopRiskRepository(),
            recoveryService: null!,
            riskRuntimeState: new InMemoryRiskRuntimeState(),
            hubContext: null!,
            securityOptions: Options.Create(new AdminSecurityOptions { ApiKey = "test", DefaultScopeKey = "acct:demo" }));
        var hub = new LivePriceHub(
            strategyHubFacade: new StrategyHubFacade(new ConfigurationBuilder().AddInMemoryCollection().Build(), new NoopStrategyEvaluationService()),
            marketDataHubFacade: null!,
            fixHubFacade: fixFacade,
            simulatorHubFacade: null!,
            riskHubFacade: riskFacade,
            telemetry: new AdminTelemetryService(),
            queryLimits: Options.Create(queryLimits ?? new AdminHubQueryLimitsOptions()))
        {
            Context = new TestHubCallerContext(connectionAborted)
        };
        return hub;
    }

    private sealed class FakeFixIdentityProvider : IFixIdentityProvider
    {
        public (string SenderCompId, string TargetCompId) GetCurrentIdentity()
            => ("SENDER-12345", "TARGET-98765");
    }

    private sealed class NoopRiskRepository : IRiskStateRepository
    {
        public ValueTask<RiskStateSnapshot?> GetAsync(string scopeKey, CancellationToken cancellationToken)
            => ValueTask.FromResult<RiskStateSnapshot?>(null);
        public ValueTask<bool> TryTransitionAsync(string scopeKey, long expectedVersion, RiskStateTransitionCommand transitionCommand, CancellationToken cancellationToken)
            => ValueTask.FromResult(false);
        public ValueTask ForceLockAsync(string scopeKey, RiskReasonCode reasonCode, CancellationToken cancellationToken)
            => ValueTask.CompletedTask;
        public ValueTask<IReadOnlyList<RiskStateTransitionEvent>> GetTransitionHistoryAsync(string scopeKey, int count, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<RiskStateTransitionEvent>>([]);
    }

    private sealed class CanceledRiskRepository : IRiskStateRepository
    {
        public ValueTask<RiskStateSnapshot?> GetAsync(string scopeKey, CancellationToken cancellationToken)
            => ValueTask.FromCanceled<RiskStateSnapshot?>(cancellationToken);
        public ValueTask<bool> TryTransitionAsync(string scopeKey, long expectedVersion, RiskStateTransitionCommand transitionCommand, CancellationToken cancellationToken)
            => ValueTask.FromCanceled<bool>(cancellationToken);
        public ValueTask ForceLockAsync(string scopeKey, RiskReasonCode reasonCode, CancellationToken cancellationToken)
            => ValueTask.FromCanceled(cancellationToken);
        public ValueTask<IReadOnlyList<RiskStateTransitionEvent>> GetTransitionHistoryAsync(string scopeKey, int count, CancellationToken cancellationToken)
            => ValueTask.FromCanceled<IReadOnlyList<RiskStateTransitionEvent>>(cancellationToken);
    }

    private sealed class NoopStrategyEvaluationService : Apex.Application.Strategies.IStrategyEvaluationService
    {
        public ValueTask<Apex.Application.Strategies.StrategyEvaluationResult> EvaluateAsync(Apex.Application.Strategies.StrategyEvaluationRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(new Apex.Application.Strategies.StrategyEvaluationResult(
                Apex.Domain.Strategies.SignalDirection.Neutral,
                null,
                0.5f,
                false,
                true,
                "neutral",
                "Mock",
                []));
    }

    private sealed class FakeAuditRepository : IKillSwitchAuditRepository
    {
        private readonly List<KillSwitchAuditTrailEntry> _rows;
        public int LastRequestedCount { get; private set; }

        public FakeAuditRepository(IEnumerable<KillSwitchAuditTrailEntry> rows)
        {
            _rows = rows.OrderByDescending(x => x.TimestampUtc).ToList();
        }

        public Task AppendAsync(KillSwitchAuditEvent auditEvent, CancellationToken cancellationToken)
        {
            _rows.Insert(0, new KillSwitchAuditTrailEntry(
                auditEvent.TimestampUtc,
                auditEvent.Actor,
                auditEvent.Reason,
                auditEvent.ScopeKey,
                auditEvent.CorrelationId,
                true));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<KillSwitchAuditTrailEntry>> ListRecentAsync(int count, CancellationToken cancellationToken)
        {
            LastRequestedCount = count;
            return Task.FromResult<IReadOnlyList<KillSwitchAuditTrailEntry>>(_rows.Take(count).ToArray());
        }
    }

    private sealed class TestHubCallerContext(CancellationToken connectionAborted) : HubCallerContext
    {
        public override string ConnectionId => "fix-test";
        public override string? UserIdentifier => "fix-user";
        public override System.Security.Claims.ClaimsPrincipal? User => null;
        public override Microsoft.AspNetCore.Http.Features.IFeatureCollection Features { get; } =
            new Microsoft.AspNetCore.Http.Features.FeatureCollection();
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override CancellationToken ConnectionAborted => connectionAborted;
        public override void Abort() { }
    }
}
