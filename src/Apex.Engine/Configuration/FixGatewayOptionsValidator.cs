using Microsoft.Extensions.Options;
using Apex.Contracts.Configuration;

namespace Apex.Engine.Configuration;

public sealed class FixGatewayOptionsValidator : IValidateOptions<FixGatewayOptions>
{
    public ValidateOptionsResult Validate(string? name, FixGatewayOptions options)
    {
        if (options.DemoMode)
        {
            return ValidateOptionsResult.Success;
        }

        if (string.IsNullOrWhiteSpace(options.TradeConfigPath))
        {
            return ValidateOptionsResult.Fail("FIX:TradeConfigPath is required.");
        }

        if (options.EnableMarketDataSession && string.IsNullOrWhiteSpace(options.MarketDataConfigPath))
        {
            return ValidateOptionsResult.Fail("FIX:MarketDataConfigPath is required when market data session is enabled.");
        }

        if (options.ReconnectIntervalSeconds is < 1 or > 2)
        {
            return ValidateOptionsResult.Fail("FIX:ReconnectIntervalSeconds must be between 1 and 2.");
        }

        if (options.MaxReconnectAttempts < 1)
        {
            return ValidateOptionsResult.Fail("FIX:MaxReconnectAttempts must be >= 1.");
        }

        if (options.InitialReconnectBackoffMs < 100)
        {
            return ValidateOptionsResult.Fail("FIX:InitialReconnectBackoffMs must be >= 100.");
        }

        var secretVariables = new[]
        {
            options.SenderCompIdSecretEnvVar,
            options.TargetCompIdSecretEnvVar,
            options.PasswordSecretEnvVar
        };

        if (secretVariables.Any(string.IsNullOrWhiteSpace))
        {
            return ValidateOptionsResult.Fail("FIX secret environment variable names must be configured.");
        }

        foreach (var envVar in secretVariables.Distinct(StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(envVar)))
            {
                return ValidateOptionsResult.Fail($"Missing required FIX secret environment variable: {envVar}.");
            }
        }

        if (!ValidateConfigFile(options.TradeConfigPath, options.RequireTlsTransport, options.ProductionMode, out var tradeError))
        {
            return ValidateOptionsResult.Fail($"Invalid trade FIX config: {tradeError}");
        }

        if (options.EnableMarketDataSession &&
            !ValidateConfigFile(options.MarketDataConfigPath!, options.RequireTlsTransport, options.ProductionMode, out var marketDataError))
        {
            return ValidateOptionsResult.Fail($"Invalid market-data FIX config: {marketDataError}");
        }

        return ValidateOptionsResult.Success;
    }

    private static bool ValidateConfigFile(string path, bool requireTls, bool productionMode, out string error)
    {
        if (!File.Exists(path))
        {
            error = "file does not exist.";
            return false;
        }

        var kv = ParseFixConfig(path);
        if (requireTls && !(kv.TryGetValue("SSLEnable", out var ssl) && string.Equals(ssl, "Y", StringComparison.OrdinalIgnoreCase)))
        {
            error = "SSLEnable=Y is required.";
            return false;
        }

        if (productionMode)
        {
            if ((kv.TryGetValue("ResetOnLogon", out var rol) && string.Equals(rol, "Y", StringComparison.OrdinalIgnoreCase)) ||
                (kv.TryGetValue("ResetOnLogout", out var rolo) && string.Equals(rolo, "Y", StringComparison.OrdinalIgnoreCase)) ||
                (kv.TryGetValue("ResetOnDisconnect", out var rod) && string.Equals(rod, "Y", StringComparison.OrdinalIgnoreCase)))
            {
                error = "sequence reset flags are forbidden in production mode.";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    private static Dictionary<string, string> ParseFixConfig(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("[", StringComparison.Ordinal))
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0 || separator >= line.Length - 1)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            result[key] = value;
        }

        return result;
    }
}
