using Apex.Contracts.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Apex.Engine.Health;

public sealed class DependencyReadinessHealthCheck : IHealthCheck
{
    private readonly FixGatewayOptions _fixOptions;
    private readonly IRedisReadinessProbe _redisReadinessProbe;

    public DependencyReadinessHealthCheck(
        IOptions<FixGatewayOptions> fixOptions,
        IRedisReadinessProbe redisReadinessProbe)
    {
        _fixOptions = fixOptions.Value;
        _redisReadinessProbe = redisReadinessProbe;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (!_fixOptions.DemoMode)
        {
            if (string.IsNullOrWhiteSpace(_fixOptions.TradeConfigPath) || !File.Exists(_fixOptions.TradeConfigPath))
            {
                return HealthCheckResult.Unhealthy("FIX trade configuration file is missing.");
            }

            if (_fixOptions.EnableMarketDataSession &&
                (string.IsNullOrWhiteSpace(_fixOptions.MarketDataConfigPath) || !File.Exists(_fixOptions.MarketDataConfigPath)))
            {
                return HealthCheckResult.Unhealthy("FIX market data configuration file is missing.");
            }
        }

        var redisOk = await _redisReadinessProbe.IsReadyAsync(cancellationToken);
        if (!redisOk)
        {
            return HealthCheckResult.Unhealthy("Redis probe failed.");
        }

        return HealthCheckResult.Healthy("Dependencies are healthy.");
    }
}
