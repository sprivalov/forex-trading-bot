using Apex.Admin.Hubs;
using Apex.Application.Admin;
using Apex.Application.Shutdown;
using Apex.Contracts.Configuration;

namespace Apex.Admin.Services;

public sealed class FixSessionStatusFactory
{
    private readonly IFixIdentityProvider _identityProvider;
    private readonly DemoFixHealthState? _demoHealthState;

    public FixSessionStatusFactory(IFixIdentityProvider identityProvider, DemoFixHealthState? demoHealthState = null)
    {
        _identityProvider = identityProvider;
        _demoHealthState = demoHealthState;
    }

    public FixSessionStatusDto Build(IFixSessionManager fixSessionManager, FixGatewayOptions options)
    {
        var isDemo = options.DemoMode;
        var health = fixSessionManager.GetHealthSnapshot();
        var connected = isDemo ? _demoHealthState is not null : health.TradeConnected;
        var reconnecting = !isDemo && !connected && health.ReconnectAttempts > 0 && !health.TradeCircuitOpen;
        var state = connected ? "Connected" : reconnecting ? "Reconnecting" : "Disconnected";
        var identity = _identityProvider.GetCurrentIdentity();
        var config = new FixConfigurationSummaryResponse(
            options.RequireTlsTransport,
            MaskPath(options.TradeConfigPath),
            options.ProductionMode,
            options.MaxReconnectAttempts,
            BuildBackoffPolicy(options.InitialReconnectBackoffMs, options.MaxReconnectAttempts));

        FixConnectionHealthResponse connectionHealth;
        if (isDemo && _demoHealthState is not null)
        {
            var dh = _demoHealthState.GetSnapshot();
            connectionHealth = new FixConnectionHealthResponse(
                LastHeartbeatUtc: dh.LastHeartbeatUtc,
                SequenceIn: dh.SequenceIn,
                SequenceOut: dh.SequenceOut,
                Uptime: dh.Uptime,
                DemoInfo: "FIX gateway is in demo mode — simulated heartbeat active.",
                ReconnectAttempts: 0,
                TradeCircuitOpen: false,
                DroppedExecutionEvents: 0);
        }
        else
        {
            connectionHealth = new FixConnectionHealthResponse(
                LastHeartbeatUtc: null,
                SequenceIn: null,
                SequenceOut: null,
                Uptime: null,
                DemoInfo: isDemo ? "FIX gateway is in demo mode - no live connection." : null,
                ReconnectAttempts: health.ReconnectAttempts,
                TradeCircuitOpen: health.TradeCircuitOpen,
                DroppedExecutionEvents: health.DroppedExecutionEvents);
        }

        return new FixSessionStatusDto(
            state,
            isDemo ? "Demo Mode" : "Production Mode",
            MaskIdentity(identity.SenderCompId),
            MaskIdentity(identity.TargetCompId),
            IsNullTradingGateway: isDemo,
            config,
            connectionHealth);
    }

    private static string BuildBackoffPolicy(int initialBackoffMs, int maxAttempts)
    {
        var parts = new List<string>();
        for (var i = 0; i < Math.Max(1, maxAttempts); i++)
        {
            var ms = Math.Min(initialBackoffMs * (1 << i), 30_000);
            parts.Add($"{Math.Max(1, ms / 1000)}s");
        }

        return string.Join("/", parts);
    }

    private static string MaskIdentity(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "N/A";
        }

        var trimmed = value.Trim();
        return trimmed.Length <= 4 ? "****" : $"{new string('*', trimmed.Length - 4)}{trimmed[^4..]}";
    }

    private static string MaskPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "N/A";
        }

        var fileName = Path.GetFileName(path);
        return string.IsNullOrWhiteSpace(fileName) ? "hidden" : $".../{fileName}";
    }
}
