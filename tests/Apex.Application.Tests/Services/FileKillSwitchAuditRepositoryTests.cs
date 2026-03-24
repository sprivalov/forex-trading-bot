using Apex.Application.Admin;
using Apex.Admin.Security;
using Apex.Admin.Services;
using Microsoft.Extensions.Options;

namespace Apex.Application.Tests.Services;

public sealed class FileKillSwitchAuditRepositoryTests
{
    [Fact]
    public async Task ListRecentAsync_ReturnsNewestFirst()
    {
        var path = Path.Combine(Path.GetTempPath(), $"kill-switch-audit-{Guid.NewGuid():N}.jsonl");
        try
        {
            var repo = Create(path);
            var t1 = new DateTime(2026, 3, 24, 10, 0, 0, DateTimeKind.Utc);
            var t2 = t1.AddMinutes(1);

            await repo.AppendAsync(new KillSwitchAuditEvent("admin", "acct:demo", "reason-1", t1, "c1"), CancellationToken.None);
            await repo.AppendAsync(new KillSwitchAuditEvent("admin", "acct:demo", "reason-2", t2, "c2"), CancellationToken.None);

            var rows = await repo.ListRecentAsync(10, CancellationToken.None);

            Assert.Equal(2, rows.Count);
            Assert.Equal("c2", rows[0].CorrelationId);
            Assert.Equal("c1", rows[1].CorrelationId);
            Assert.All(rows, x => Assert.True(x.Persisted));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task ListRecentAsync_RespectsCountCap()
    {
        var path = Path.Combine(Path.GetTempPath(), $"kill-switch-audit-{Guid.NewGuid():N}.jsonl");
        try
        {
            var repo = Create(path);
            var now = DateTime.UtcNow;
            await repo.AppendAsync(new KillSwitchAuditEvent("a", "acct:demo", "r1", now, "x1"), CancellationToken.None);
            await repo.AppendAsync(new KillSwitchAuditEvent("a", "acct:demo", "r2", now.AddSeconds(1), "x2"), CancellationToken.None);

            var rows = await repo.ListRecentAsync(1, CancellationToken.None);

            Assert.Single(rows);
            Assert.Equal("x2", rows[0].CorrelationId);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static FileKillSwitchAuditRepository Create(string path)
    {
        var options = Options.Create(new AdminSecurityOptions
        {
            ApiKey = "test",
            DefaultScopeKey = "acct:demo",
            KillSwitchAuditPath = path
        });
        return new FileKillSwitchAuditRepository(options);
    }
}
