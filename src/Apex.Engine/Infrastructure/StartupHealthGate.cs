using Apex.Application.AI;
using Apex.Application.Risk;
using Apex.Contracts.Configuration;
using Apex.Engine.Configuration;
using Apex.Engine.Services;
using Apex.Infrastructure.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Apex.Engine.Infrastructure;

internal static class StartupHealthGate
{
    public static async Task EnsureHealthyAsync(IHost app, CancellationToken cancellationToken)
    {
        using var scope = app.Services.CreateScope();
        var hostEnvironment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        _ = scope.ServiceProvider.GetRequiredService<IOptions<FixGatewayOptions>>().Value;
        _ = scope.ServiceProvider.GetRequiredService<IOptions<RedisOptions>>().Value;
        var aiOptions = scope.ServiceProvider.GetRequiredService<IOptions<MlNetConfidenceScorerOptions>>().Value;
        AiModeSecurityGuard.EnsureAllowed(hostEnvironment, aiOptions);
        var riskOptions = scope.ServiceProvider.GetRequiredService<IOptions<RiskStateOptions>>().Value;
        var healthCheckService = scope.ServiceProvider.GetRequiredService<HealthCheckService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("StartupHealthGate");
        var report = await healthCheckService.CheckHealthAsync(cancellationToken);
        if (report.Status != HealthStatus.Healthy)
        {
            var reasons = string.Join("; ", report.Entries.Select(e => $"{e.Key}: {e.Value.Description}"));
            logger.LogError("Startup blocked by unhealthy dependencies: {Reasons}", reasons);
            throw new InvalidOperationException($"Startup blocked by health checks: {reasons}");
        }

        var recoveryService = scope.ServiceProvider.GetRequiredService<RiskStateRecoveryService>();
        await recoveryService.RecoverAsync(riskOptions.ScopeKey, cancellationToken);
        var riskRuntime = scope.ServiceProvider.GetRequiredService<IRiskRuntimeState>();
        logger.LogInformation(
            "Risk startup recovery status: {Status}; system state: {SystemState}",
            riskRuntime.StartupRecoveryStatus,
            riskRuntime.CurrentSnapshot.SystemState);
    }
}
