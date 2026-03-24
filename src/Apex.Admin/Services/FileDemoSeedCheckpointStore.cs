using System.Text.Json;
using Apex.Application.Admin;

namespace Apex.Admin.Services;

public sealed class FileDemoSeedCheckpointStore : IDemoSeedCheckpointStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _path;

    public FileDemoSeedCheckpointStore()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "data");
        Directory.CreateDirectory(root);
        _path = Path.Combine(root, "demo-seed-checkpoints.json");
    }

    public async Task<DemoSeedCheckpoint?> GetAsync(string scopeKey, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var all = await ReadAllAsync(cancellationToken);
            return all.TryGetValue(scopeKey, out var checkpoint) ? checkpoint : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(DemoSeedCheckpoint checkpoint, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var all = await ReadAllAsync(cancellationToken);
            all[checkpoint.ScopeKey] = checkpoint;
            var json = JsonSerializer.Serialize(all, JsonOptions);
            await File.WriteAllTextAsync(_path, json, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<string, DemoSeedCheckpoint>> ReadAllAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            return new Dictionary<string, DemoSeedCheckpoint>(StringComparer.Ordinal);
        }

        var json = await File.ReadAllTextAsync(_path, cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, DemoSeedCheckpoint>(StringComparer.Ordinal);
        }

        return JsonSerializer.Deserialize<Dictionary<string, DemoSeedCheckpoint>>(json, JsonOptions)
               ?? new Dictionary<string, DemoSeedCheckpoint>(StringComparer.Ordinal);
    }
}
