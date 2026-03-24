using Apex.Application.Admin;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Apex.Infrastructure.Fix;

public sealed class FixIdentityProvider : IFixIdentityProvider
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<FixIdentityProvider> _logger;

    public FixIdentityProvider(IConfiguration configuration, ILogger<FixIdentityProvider> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public (string SenderCompId, string TargetCompId) GetCurrentIdentity()
    {
        var senderEnvVar = _configuration["FIX:SenderCompIdSecretEnvVar"] ?? "FIX_SENDER_COMP_ID";
        var targetEnvVar = _configuration["FIX:TargetCompIdSecretEnvVar"] ?? "FIX_TARGET_COMP_ID";
        var configPath = _configuration["FIX:TradeConfigPath"] ?? string.Empty;
        var sender = Environment.GetEnvironmentVariable(senderEnvVar);
        var target = Environment.GetEnvironmentVariable(targetEnvVar);

        try
        {
            if (File.Exists(configPath))
            {
                foreach (var rawLine in File.ReadLines(configPath))
                {
                    var line = rawLine.Trim();
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal) || !line.Contains('='))
                    {
                        continue;
                    }

                    var split = line.Split('=', 2, StringSplitOptions.TrimEntries);
                    if (split.Length != 2)
                    {
                        continue;
                    }

                    if (string.Equals(split[0], "SenderCompID", StringComparison.OrdinalIgnoreCase))
                    {
                        sender = split[1];
                    }
                    else if (string.Equals(split[0], "TargetCompID", StringComparison.OrdinalIgnoreCase))
                    {
                        target = split[1];
                    }
                }
            }
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Unable to read FIX identity from config path. Falling back to environment/default values.");
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Access denied reading FIX identity config path. Falling back to environment/default values.");
        }

        return (sender ?? "N/A", target ?? "N/A");
    }
}
