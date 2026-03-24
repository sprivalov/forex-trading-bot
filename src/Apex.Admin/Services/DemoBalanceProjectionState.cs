using System.Text.Json;

namespace Apex.Admin.Services;

internal sealed class DemoBalanceProjectionState
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private const decimal StartingBalance = 10_000m;
    private const int MaxHistoryPoints = 500;
    private static readonly TimeSpan HistoryStep = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PersistThrottle = TimeSpan.FromSeconds(2);

    private readonly string _path;
    private readonly Dictionary<string, PositionState> _positions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, decimal> _midBySymbol = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DemoBalanceHistoryPoint> _history = [];

    private decimal _realizedPnl;
    private decimal _fees;
    private DateTime _lastHistoryTimestampUtc = DateTime.MinValue;
    private DateTime _lastPersistUtc = DateTime.MinValue;
    private int _persistQueued;
    private int _persistRequestedWhileRunning;

    public DemoBalanceProjectionState(string? path = null)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            var root = Path.Combine(AppContext.BaseDirectory, "data");
            Directory.CreateDirectory(root);
            _path = Path.Combine(root, "demo-balance-history.json");
        }
        else
        {
            var parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(parent))
            {
                Directory.CreateDirectory(parent);
            }

            _path = path;
        }

        TryLoad();
        EnsureSeededHistory();
    }

    public DemoBalanceSnapshot GetSnapshot()
    {
        var unrealized = ComputeUnrealizedPnl();
        var balance = StartingBalance + _realizedPnl - _fees;
        var equity = balance + unrealized;
        var usedMargin = ComputeUsedMargin();
        var freeMargin = equity - usedMargin;
        return new DemoBalanceSnapshot(
            decimal.Round(balance, 4),
            decimal.Round(equity, 4),
            decimal.Round(freeMargin, 4),
            decimal.Round(usedMargin, 4),
            decimal.Round(_realizedPnl, 4),
            decimal.Round(unrealized, 4),
            DateTime.UtcNow);
    }

    public IReadOnlyList<DemoBalanceHistoryPoint> GetHistory(int count)
    {
        var take = Math.Max(1, count);
        if (_history.Count <= take) return _history.ToArray();
        return _history.Skip(Math.Max(0, _history.Count - take)).ToArray();
    }

    public DemoBalanceSnapshot ApplyMark(string symbol, decimal bid, decimal ask)
    {
        _midBySymbol[symbol] = (bid + ask) / 2m;
        return CaptureSnapshot(persist: false);
    }

    public DemoBalanceSnapshot ApplySimulatedTrade(
        string symbol,
        decimal markPrice,
        decimal signedQuantity,
        decimal leverage,
        decimal realizedPnlDelta)
    {
        if (!_midBySymbol.ContainsKey(symbol)) _midBySymbol[symbol] = markPrice;
        if (signedQuantity != 0m) UpsertPosition(symbol, markPrice, signedQuantity, leverage);
        _realizedPnl += realizedPnlDelta;
        return CaptureSnapshot(persist: true);
    }

    private DemoBalanceSnapshot CaptureSnapshot(bool persist)
    {
        var snapshot = GetSnapshot();
        if (snapshot.UpdatedAtUtc - _lastHistoryTimestampUtc >= HistoryStep)
        {
            _history.Add(new DemoBalanceHistoryPoint(snapshot.UpdatedAtUtc, snapshot.Balance, snapshot.Equity, snapshot.FreeMargin));
            while (_history.Count > MaxHistoryPoints) _history.RemoveAt(0);
            _lastHistoryTimestampUtc = snapshot.UpdatedAtUtc;
            persist = true;
        }
        if (persist) Persist();
        return snapshot;
    }

    private void EnsureSeededHistory()
    {
        if (_history.Count > 0) return;
        var now = DateTime.UtcNow;
        _history.Add(new DemoBalanceHistoryPoint(now, StartingBalance, StartingBalance, StartingBalance));
        _lastHistoryTimestampUtc = now;
        QueuePersist(force: true);
    }

    private void UpsertPosition(string symbol, decimal markPrice, decimal signedQuantity, decimal leverage)
    {
        if (!_positions.TryGetValue(symbol, out var existing))
        { _positions[symbol] = new PositionState(signedQuantity, markPrice, Math.Max(1m, leverage)); return; }

        if (Math.Sign(existing.Quantity) == Math.Sign(signedQuantity))
        {
            var combinedQuantity = existing.Quantity + signedQuantity;
            var weightedEntry = combinedQuantity == 0m
                ? markPrice
                : ((existing.EntryPrice * existing.Quantity) + (markPrice * signedQuantity)) / combinedQuantity;
            _positions[symbol] = existing with { Quantity = combinedQuantity, EntryPrice = weightedEntry };
            return;
        }

        var closingQuantity = Math.Min(Math.Abs(existing.Quantity), Math.Abs(signedQuantity));
        var sign = Math.Sign(existing.Quantity);
        var realized = closingQuantity * (markPrice - existing.EntryPrice) * sign;
        _realizedPnl += realized;

        var remainder = existing.Quantity + signedQuantity;
        if (remainder == 0m) _positions.Remove(symbol);
        else _positions[symbol] = new PositionState(remainder, markPrice, Math.Max(1m, leverage));
    }

    private decimal ComputeUnrealizedPnl()
    {
        decimal total = 0m;
        foreach (var (symbol, position) in _positions)
        {
            if (!_midBySymbol.TryGetValue(symbol, out var mid)) continue;
            var sign = Math.Sign(position.Quantity);
            total += Math.Abs(position.Quantity) * (mid - position.EntryPrice) * sign;
        }
        return total;
    }

    private decimal ComputeUsedMargin()
    {
        decimal total = 0m;
        foreach (var (symbol, position) in _positions)
        {
            if (!_midBySymbol.TryGetValue(symbol, out var mid)) continue;
            total += Math.Abs(position.Quantity * mid) / Math.Max(1m, position.Leverage);
        }
        return total;
    }

    private void TryLoad()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var json = File.ReadAllText(_path);
            if (string.IsNullOrWhiteSpace(json)) return;
            var persisted = JsonSerializer.Deserialize<PersistedState>(json, JsonOptions);
            if (persisted is null) return;
            _realizedPnl = persisted.RealizedPnl;
            _fees = persisted.Fees;
            _positions.Clear();
            foreach (var position in persisted.Positions)
            {
                _positions[position.Symbol] = new PositionState(position.Quantity, position.EntryPrice, position.Leverage);
            }

            _midBySymbol.Clear();
            foreach (var mark in persisted.MidBySymbol)
            {
                _midBySymbol[mark.Key] = mark.Value;
            }

            _history.Clear();
            _history.AddRange(persisted.History.OrderBy(x => x.TimestampUtc));
            if (_history.Count > 0) _lastHistoryTimestampUtc = _history[^1].TimestampUtc;
            _lastPersistUtc = DateTime.UtcNow;
        }
        catch
        {
            _positions.Clear();
            _midBySymbol.Clear();
            _history.Clear();
            _realizedPnl = 0m;
            _fees = 0m;
            _lastHistoryTimestampUtc = DateTime.MinValue;
        }
    }

    private void Persist()
    {
        QueuePersist(force: true);
    }

    private void QueuePersist(bool force)
    {
        var now = DateTime.UtcNow;
        if (!force && now - _lastPersistUtc < PersistThrottle) return;
        if (Interlocked.CompareExchange(ref _persistQueued, 1, 0) != 0) { Interlocked.Exchange(ref _persistRequestedWhileRunning, 1); return; }

        var payload = new PersistedState(
            _realizedPnl,
            _fees,
            _positions.Select(x => new PersistedPosition(x.Key, x.Value.Quantity, x.Value.EntryPrice, x.Value.Leverage)).ToArray(),
            new Dictionary<string, decimal>(_midBySymbol, StringComparer.OrdinalIgnoreCase),
            _history.ToArray());

        _ = Task.Run(async () =>
        {
            try
            {
                await PersistAtomicAsync(payload);
            }
            finally
            {
                Interlocked.Exchange(ref _persistQueued, 0);
                if (Interlocked.Exchange(ref _persistRequestedWhileRunning, 0) == 1) QueuePersist(force: true);
            }
        });
    }

    private async Task PersistAtomicAsync(PersistedState payload)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var tmpPath = $"{_path}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllTextAsync(tmpPath, json);

        if (File.Exists(_path)) File.Replace(tmpPath, _path, destinationBackupFileName: null, ignoreMetadataErrors: true);
        else File.Move(tmpPath, _path);
        _lastPersistUtc = DateTime.UtcNow;
    }

    private sealed record PositionState(decimal Quantity, decimal EntryPrice, decimal Leverage);
    private sealed record PersistedPosition(string Symbol, decimal Quantity, decimal EntryPrice, decimal Leverage);
    private sealed record PersistedState(
        decimal RealizedPnl,
        decimal Fees,
        IReadOnlyList<PersistedPosition> Positions,
        IReadOnlyDictionary<string, decimal> MidBySymbol,
        IReadOnlyList<DemoBalanceHistoryPoint> History);
}
