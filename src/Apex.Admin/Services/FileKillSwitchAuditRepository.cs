using System.Text.Json;
using Apex.Application.Admin;
using Apex.Admin.Security;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Services;

public sealed class FileKillSwitchAuditRepository : IKillSwitchAuditRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public FileKillSwitchAuditRepository(IOptions<AdminSecurityOptions> options)
    {
        var configuredPath = options.Value.KillSwitchAuditPath;
        _filePath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(AppContext.BaseDirectory, "data", "kill-switch-audit.jsonl")
            : configuredPath;
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    public async Task AppendAsync(KillSwitchAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(auditEvent, JsonOptions) + Environment.NewLine;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllTextAsync(_filePath, payload, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<KillSwitchAuditTrailEntry>> ListRecentAsync(int count, CancellationToken cancellationToken)
    {
        var capped = Math.Clamp(count, 1, 500);
        if (!File.Exists(_filePath))
        {
            return [];
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var lines = await File.ReadAllLinesAsync(_filePath, cancellationToken);
            var entries = new List<KillSwitchAuditTrailEntry>(lines.Length);
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                try
                {
                    var parsed = JsonSerializer.Deserialize<KillSwitchAuditEvent>(line, JsonOptions);
                    if (parsed is null)
                    {
                        continue;
                    }

                    entries.Add(new KillSwitchAuditTrailEntry(
                        parsed.TimestampUtc,
                        parsed.Actor,
                        parsed.Reason,
                        parsed.ScopeKey,
                        parsed.CorrelationId,
                        Persisted: true));
                }
                catch (JsonException)
                {
                    // Ignore malformed lines so one bad record does not block the table.
                }
            }

            return entries
                .OrderByDescending(x => x.TimestampUtc)
                .Take(capped)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }
}
