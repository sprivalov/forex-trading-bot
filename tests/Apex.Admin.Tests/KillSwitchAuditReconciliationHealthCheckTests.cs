using System.Diagnostics.Metrics;
using Apex.Admin.Services;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Apex.Application.Tests;

public sealed class KillSwitchAuditReconciliationHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_ReturnsHealthy_WhenNoMismatchRecorded()
    {
        using var meter = new Meter("Apex.Admin.Tests");
        var monitor = new KillSwitchAuditReconciliationMonitor(meter);
        var sut = new KillSwitchAuditReconciliationHealthCheck(monitor);

        var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthy_AfterAuditMismatch()
    {
        using var meter = new Meter("Apex.Admin.Tests");
        var monitor = new KillSwitchAuditReconciliationMonitor(meter);
        monitor.RecordAttempt(auditPersisted: false);
        var sut = new KillSwitchAuditReconciliationHealthCheck(monitor);

        var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }
}
