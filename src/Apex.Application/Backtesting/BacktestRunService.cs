using System.Security.Cryptography;
using System.Text;
using Apex.Application.MarketData;
using Apex.Domain.Market;

namespace Apex.Application.Backtesting;

public sealed class BacktestRunService
{
    private readonly IPriceProvider _priceProvider;
    private readonly IVirtualClock _virtualClock;
    private readonly SpreadPolicy _spreadPolicy;
    private readonly IReadOnlyList<ITickSubscriber> _subscribers;

    public BacktestRunService(
        IPriceProvider priceProvider,
        IVirtualClock virtualClock,
        SpreadPolicy spreadPolicy,
        IReadOnlyList<ITickSubscriber> subscribers)
    {
        _priceProvider = priceProvider;
        _virtualClock = virtualClock;
        _spreadPolicy = spreadPolicy;
        _subscribers = subscribers;
    }

    public Task<BacktestRunResult> RunAsync(decimal atr, CancellationToken cancellationToken)
        => RunAsync(atr, cancellationToken, BacktestRunOptions.Default);

    public async Task<BacktestRunResult> RunAsync(decimal atr, CancellationToken cancellationToken, BacktestRunOptions options)
    {
        StringBuilder? equityBuilder = options.CaptureArtifacts ? new StringBuilder(512) : null;
        var tickCount = 0L;
        var acks = new ValueTask[_subscribers.Count];

        await foreach (var tick in _priceProvider.ReadTicksAsync(cancellationToken).ConfigureAwait(false))
        {
            var spreadAdjusted = _spreadPolicy.Apply(tick.Bid, tick.Ask, atr);
            var adjustedTick = new TickData(
                tick.Symbol,
                spreadAdjusted.Bid,
                spreadAdjusted.Ask,
                DateTime.SpecifyKind(tick.TimestampUtc, DateTimeKind.Utc));

            for (var i = 0; i < _subscribers.Count; i++)
            {
                acks[i] = _subscribers[i].OnTickAsync(adjustedTick, cancellationToken);
            }

            await _virtualClock.AdvanceAsync(adjustedTick.TimestampUtc, acks, cancellationToken).ConfigureAwait(false);
            if (equityBuilder is not null)
            {
                equityBuilder.Append(adjustedTick.Bid).Append('|').Append(adjustedTick.Ask).Append(';');
            }
            tickCount++;
        }

        var equityCurve = equityBuilder?.ToString() ?? string.Empty;
        var hash = equityBuilder is null
            ? string.Empty
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(equityCurve)));
        return new BacktestRunResult(equityCurve, hash, tickCount);
    }
}
