using Apex.Admin.Services;

namespace Apex.Application.Tests;

public sealed class AdminTelemetryServiceTests
{
    [Fact]
    public void AddTradeEvent_TracksPnlAndLatency()
    {
        var service = new AdminTelemetryService();
        var tradeAt = DateTime.UtcNow.AddMilliseconds(-50);

        var snapshot = service.AddTradeEvent(
            pnlDelta: 12.5m,
            open: 1.1m,
            high: 1.2m,
            low: 1.09m,
            close: 1.19m,
            aiTriggered: true,
            technicalTriggered: false,
            tradeEventUtc: tradeAt);

        Assert.Equal(12.5m, snapshot.Pnl);
        Assert.True(snapshot.Candles.Count > 0);
        Assert.True((snapshot.DisplayedAtUtc - snapshot.TradeEventUtc).TotalMilliseconds >= 0);
    }
}
