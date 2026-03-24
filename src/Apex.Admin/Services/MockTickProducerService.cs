using Apex.Application.MarketData;
using Apex.Application.Orchestration;
using Apex.Domain.ValueObjects;

namespace Apex.Admin.Services;

internal sealed class MockTickProducerService : BackgroundService
{
    private readonly ILivePriceSink _sink;
    private readonly Random _rng = new(42);
    private readonly decimal[] _mids;
    private int _pairIndex;

    public MockTickProducerService(ILivePriceSink sink)
    {
        _sink = sink;
        _mids = DemoPriceWalker.DemoPairs.Select(p => p.BaseMid).ToArray();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var pair = DemoPriceWalker.DemoPairs[_pairIndex];
            var (bid, ask) = DemoPriceWalker.Next(
                ref _mids[_pairIndex], _rng,
                pair.BaseMid, pair.MinMid, pair.MaxMid,
                pair.NoiseScale, pair.PriceDecimals);

            var tick = new TickData(new Symbol(pair.Symbol), bid, ask, DateTime.UtcNow);
            await _sink.PublishAsync(tick, stoppingToken);

            _pairIndex = (_pairIndex + 1) % DemoPriceWalker.DemoPairs.Length;
            await Task.Delay(TimeSpan.FromMilliseconds(250), stoppingToken);
        }
    }
}
