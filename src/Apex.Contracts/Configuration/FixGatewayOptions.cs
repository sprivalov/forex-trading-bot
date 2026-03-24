using System.ComponentModel.DataAnnotations;

namespace Apex.Contracts.Configuration;

public sealed class FixGatewayOptions
{
    public string TradeConfigPath { get; init; } = string.Empty;

    public bool DemoMode { get; init; }

    public bool EnableMarketDataSession { get; init; }

    public string? MarketDataConfigPath { get; init; }

    public bool RequireTlsTransport { get; init; } = true;

    public bool ProductionMode { get; init; } = true;

    public string SenderCompIdSecretEnvVar { get; init; } = "FIX_SENDER_COMP_ID";

    public string TargetCompIdSecretEnvVar { get; init; } = "FIX_TARGET_COMP_ID";

    public string PasswordSecretEnvVar { get; init; } = "FIX_PASSWORD";

    [Range(1, 20)]
    public int MaxReconnectAttempts { get; init; } = 5;

    [Range(100, 30000)]
    public int InitialReconnectBackoffMs { get; init; } = 500;

    // Backward compatibility with earlier ConfigPath shape.
    public string ConfigPath => TradeConfigPath;

    [Range(1, 2)]
    public int ReconnectIntervalSeconds { get; init; } = 2;
}
