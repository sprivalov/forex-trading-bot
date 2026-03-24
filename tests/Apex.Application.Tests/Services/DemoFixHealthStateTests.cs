using Apex.Admin.Hubs;
using Apex.Admin.Services;
using Apex.Application.Admin;
using Apex.Application.Shutdown;
using Apex.Contracts.Configuration;

namespace Apex.Application.Tests.Services;

public sealed class DemoFixHealthStateTests
{
    [Fact]
    public void GetSnapshot_ReturnsInitialState()
    {
        var state = new DemoFixHealthState();
        var snap = state.GetSnapshot();

        Assert.True(snap.LastHeartbeatUtc <= DateTime.UtcNow);
        Assert.Equal(0, snap.SequenceIn);
        Assert.Equal(0, snap.SequenceOut);
        Assert.True(snap.Uptime >= TimeSpan.Zero);
    }

    [Fact]
    public void Tick_IncrementsSequencesAndUpdatesHeartbeat()
    {
        var state = new DemoFixHealthState();
        var before = state.GetSnapshot();

        state.Tick();
        state.Tick();
        state.Tick();

        var after = state.GetSnapshot();
        Assert.Equal(3, after.SequenceIn);
        Assert.Equal(3, after.SequenceOut);
        Assert.True(after.LastHeartbeatUtc >= before.LastHeartbeatUtc);
    }

    [Fact]
    public void FixSessionStatusFactory_ShowsConnectedWithDemoHealth()
    {
        var demoHealth = new DemoFixHealthState();
        demoHealth.Tick();

        var identity = new StubFixIdentityProvider("SENDER", "TARGET");
        var factory = new FixSessionStatusFactory(identity, demoHealth);
        var options = new FixGatewayOptions
        {
            DemoMode = true,
            TradeConfigPath = "test.cfg",
            ProductionMode = false,
            RequireTlsTransport = false,
            MaxReconnectAttempts = 3,
            InitialReconnectBackoffMs = 1000
        };
        var manager = new StubFixSessionManager(false);

        var status = factory.Build(manager, options);

        Assert.Equal("Connected", status.ConnectionState);
        Assert.Equal("Demo Mode", status.ModeLabel);
        Assert.True(status.IsNullTradingGateway);
        Assert.NotNull(status.Health.LastHeartbeatUtc);
        Assert.Equal(1, status.Health.SequenceIn);
        Assert.Equal(1, status.Health.SequenceOut);
        Assert.NotNull(status.Health.Uptime);
        Assert.Contains("simulated heartbeat", status.Health.DemoInfo!);
    }

    [Fact]
    public void FixSessionStatusFactory_ShowsDisconnectedWithoutDemoHealth()
    {
        var identity = new StubFixIdentityProvider("SENDER", "TARGET");
        var factory = new FixSessionStatusFactory(identity);
        var options = new FixGatewayOptions
        {
            DemoMode = true,
            TradeConfigPath = "test.cfg",
            ProductionMode = false,
            RequireTlsTransport = false,
            MaxReconnectAttempts = 3,
            InitialReconnectBackoffMs = 1000
        };
        var manager = new StubFixSessionManager(false);

        var status = factory.Build(manager, options);

        Assert.Equal("Disconnected", status.ConnectionState);
        Assert.Null(status.Health.LastHeartbeatUtc);
    }

    private sealed class StubFixIdentityProvider(string sender, string target) : IFixIdentityProvider
    {
        public (string SenderCompId, string TargetCompId) GetCurrentIdentity() => (sender, target);
    }

    private sealed class StubFixSessionManager(bool connected) : IFixSessionManager
    {
        public bool IsConnected => connected;
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task LogoutAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public FixSessionHealthSnapshot GetHealthSnapshot()
            => new(TradeConnected: connected, TradeCircuitOpen: false, ReconnectAttempts: 0, DroppedExecutionEvents: 0);
    }
}
