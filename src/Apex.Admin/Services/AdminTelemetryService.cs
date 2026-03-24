using System.Collections.Concurrent;

namespace Apex.Admin.Services;

public sealed class AdminTelemetryService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentQueue<CandlePoint> _candles = new();
    private readonly ConcurrentQueue<double> _latencyMs = new();
    private readonly DemoBalanceProjectionState _balanceProjection;
    private decimal _pnl;

    public AdminTelemetryService(string? balanceHistoryPath = null)
    {
        _balanceProjection = new DemoBalanceProjectionState(balanceHistoryPath);
    }

    /// <summary>
    /// Runs the broadcast flow atomically.
    /// Commits first so payload snapshots reflect the same state the service now holds.
    /// </summary>
    internal async Task ExecuteBroadcastFlowAsync(
        decimal pnlDelta,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        bool aiTriggered,
        bool technicalTriggered,
        DateTime? tradeEventUtc,
        Func<TradeTelemetryUpdate, CancellationToken, Task> sendAsync,
        CancellationToken cancellationToken = default)
    {
        var acquired = false;
        try
        {
            await _gate.WaitAsync(cancellationToken);
            acquired = true;
            CommitTradeEventInternal(pnlDelta, open, high, low, close, aiTriggered, technicalTriggered, tradeEventUtc);
            var update = SnapshotUnsafe();
            await sendAsync(update, cancellationToken);
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    /// <summary>
    /// Computes the telemetry update without mutating state. Used internally by ExecuteBroadcastFlowAsync.
    /// </summary>
    private TradeTelemetryUpdate ComputeTradeEventInternal(
        decimal pnlDelta,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        bool aiTriggered,
        bool technicalTriggered,
        DateTime? tradeEventUtc)
    {
        var at = tradeEventUtc ?? DateTime.UtcNow;
        var now = DateTime.UtcNow;
        var newPnl = _pnl + pnlDelta;
        var candles = _candles.ToArray();
        var newCandles = new List<CandlePoint>(candles) { new CandlePoint(at, open, high, low, close, aiTriggered, technicalTriggered) };
        while (newCandles.Count > 120)
            newCandles.RemoveAt(0);
        return new TradeTelemetryUpdate(newPnl, at, now, newCandles.ToArray(), _balanceProjection.GetSnapshot());
    }

    /// <summary>
    /// Applies the trade event to internal state. Used internally by ExecuteBroadcastFlowAsync.
    /// </summary>
    private void CommitTradeEventInternal(
        decimal pnlDelta,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        bool aiTriggered,
        bool technicalTriggered,
        DateTime? tradeEventUtc)
    {
        _pnl += pnlDelta;
        var at = tradeEventUtc ?? DateTime.UtcNow;
        _candles.Enqueue(new CandlePoint(at, open, high, low, close, aiTriggered, technicalTriggered));
        while (_candles.Count > 120)
            _candles.TryDequeue(out _);
        var now = DateTime.UtcNow;
        _latencyMs.Enqueue((now - at).TotalMilliseconds);
        while (_latencyMs.Count > 200)
            _latencyMs.TryDequeue(out _);

        _balanceProjection.ApplyMark("EURUSD", close, close);
    }

    /// <summary>
    /// Computes the telemetry update that would result from adding this trade event, without mutating state.
    /// For broadcast flow, use ExecuteBroadcastFlowAsync instead to avoid TOCTOU races.
    /// </summary>
    public TradeTelemetryUpdate ComputeTradeEvent(
        decimal pnlDelta,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        bool aiTriggered,
        bool technicalTriggered,
        DateTime? tradeEventUtc = null)
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            return ComputeTradeEventInternal(pnlDelta, open, high, low, close, aiTriggered, technicalTriggered, tradeEventUtc);
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    /// <summary>
    /// Applies the trade event to internal state. Call only after successful broadcast to avoid divergence.
    /// </summary>
    public void CommitTradeEvent(
        decimal pnlDelta,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        bool aiTriggered,
        bool technicalTriggered,
        DateTime? tradeEventUtc = null)
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            CommitTradeEventInternal(pnlDelta, open, high, low, close, aiTriggered, technicalTriggered, tradeEventUtc);
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    public TradeTelemetryUpdate AddTradeEvent(
        decimal pnlDelta,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        bool aiTriggered,
        bool technicalTriggered,
        DateTime? tradeEventUtc = null)
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            _pnl += pnlDelta;
            var at = tradeEventUtc ?? DateTime.UtcNow;
            _candles.Enqueue(new CandlePoint(at, open, high, low, close, aiTriggered, technicalTriggered));
            while (_candles.Count > 120)
                _candles.TryDequeue(out _);
            var now = DateTime.UtcNow;
            _latencyMs.Enqueue((now - at).TotalMilliseconds);
            while (_latencyMs.Count > 200)
                _latencyMs.TryDequeue(out _);
            return new TradeTelemetryUpdate(_pnl, at, now, _candles.ToArray(), _balanceProjection.GetSnapshot());
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    public TradeTelemetryUpdate Snapshot()
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            return SnapshotUnsafe();
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    private TradeTelemetryUpdate SnapshotUnsafe()
    {
        var now = DateTime.UtcNow;
        return new TradeTelemetryUpdate(_pnl, now, now, _candles.ToArray(), _balanceProjection.GetSnapshot());
    }

    public DemoBalanceSnapshot GetBalanceSnapshot()
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            return _balanceProjection.GetSnapshot();
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    public IReadOnlyList<DemoBalanceHistoryPoint> GetBalanceHistory(int count = 50)
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            return _balanceProjection.GetHistory(count);
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    public DemoBalanceSnapshot ApplyMark(string symbol, decimal bid, decimal ask)
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            return _balanceProjection.ApplyMark(symbol, bid, ask);
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    public DemoBalanceSnapshot ApplySimulatedTrade(
        string symbol,
        decimal markPrice,
        decimal signedQuantity,
        decimal leverage,
        decimal realizedPnlDelta = 0m)
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            return _balanceProjection.ApplySimulatedTrade(symbol, markPrice, signedQuantity, leverage, realizedPnlDelta);
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }

    public double P95LatencyMs()
    {
        var acquired = false;
        try
        {
            _gate.Wait();
            acquired = true;
            var sample = _latencyMs.ToArray();
            if (sample.Length == 0)
                return 0d;
            Array.Sort(sample);
            var index = (int)Math.Ceiling(sample.Length * 0.95) - 1;
            index = Math.Clamp(index, 0, sample.Length - 1);
            return sample[index];
        }
        finally
        {
            if (acquired)
                _gate.Release();
        }
    }
}
