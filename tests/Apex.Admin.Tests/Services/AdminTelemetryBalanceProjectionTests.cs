using Apex.Admin.Services;

namespace Apex.Admin.Tests.Services;

public sealed class AdminTelemetryBalanceProjectionTests
{
    [Fact]
    public void GetBalanceSnapshot_DefaultsToSeededDemoCapital()
    {
        var historyPath = Path.Combine(Path.GetTempPath(), $"demo-balance-{Guid.NewGuid():N}.json");
        var service = new AdminTelemetryService(historyPath);

        var snapshot = service.GetBalanceSnapshot();

        Assert.Equal(10_000m, snapshot.Balance);
        Assert.Equal(10_000m, snapshot.Equity);
        Assert.Equal(10_000m, snapshot.FreeMargin);
        Assert.Equal(0m, snapshot.UsedMargin);

        if (File.Exists(historyPath))
        {
            File.Delete(historyPath);
        }
    }

    [Fact]
    public void ComputeAndCommitTradeEvent_BalanceSnapshotRemainsStateConsistent()
    {
        var historyPath = Path.Combine(Path.GetTempPath(), $"demo-balance-{Guid.NewGuid():N}.json");
        try
        {
            var service = new AdminTelemetryService(historyPath);
            var preview = service.ComputeTradeEvent(
                pnlDelta: 10m,
                open: 1.10m,
                high: 1.11m,
                low: 1.09m,
                close: 1.105m,
                aiTriggered: true,
                technicalTriggered: false);

            service.CommitTradeEvent(
                pnlDelta: 10m,
                open: 1.10m,
                high: 1.11m,
                low: 1.09m,
                close: 1.105m,
                aiTriggered: true,
                technicalTriggered: false);

            var committed = service.GetBalanceSnapshot();
            Assert.NotNull(preview.Balance);
            Assert.Equal(committed.Balance, preview.Balance!.Balance);
            Assert.Equal(committed.Equity, preview.Balance!.Equity);
            Assert.Equal(committed.FreeMargin, preview.Balance!.FreeMargin);
        }
        finally
        {
            if (File.Exists(historyPath))
            {
                File.Delete(historyPath);
            }
        }
    }

    [Fact]
    public void ApplySimulatedTrade_ThenMark_UpdatesUnrealizedAndMargin()
    {
        var service = new AdminTelemetryService();
        service.ApplySimulatedTrade(symbol: "EURUSD", markPrice: 1.1000m, signedQuantity: 10_000m, leverage: 30m, realizedPnlDelta: 0m);

        var afterMark = service.ApplyMark("EURUSD", bid: 1.1010m, ask: 1.1012m);

        Assert.True(afterMark.UnrealizedPnl > 0m);
        Assert.True(afterMark.UsedMargin > 0m);
        Assert.True(afterMark.Equity > afterMark.Balance);
        Assert.NotEmpty(service.GetBalanceHistory(10));
    }

    [Fact]
    public void SnapshotState_PersistsAcrossRestart_WhenHistoryPathProvided()
    {
        var historyPath = Path.Combine(Path.GetTempPath(), $"demo-balance-{Guid.NewGuid():N}.json");
        try
        {
            var writer = new AdminTelemetryService(historyPath);
            writer.ApplySimulatedTrade(symbol: "EURUSD", markPrice: 1.1000m, signedQuantity: 10_000m, leverage: 30m, realizedPnlDelta: 25m);
            writer.ApplyMark("EURUSD", bid: 1.1008m, ask: 1.1010m);
            var expected = writer.GetBalanceSnapshot();
            var deadline = DateTime.UtcNow.AddSeconds(2);
            while (!File.Exists(historyPath) && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(25);
            }
            Thread.Sleep(50);

            var reader = new AdminTelemetryService(historyPath);
            var restored = reader.GetBalanceSnapshot();

            Assert.Equal(expected.Balance, restored.Balance);
            Assert.Equal(expected.RealizedPnl, restored.RealizedPnl);
        }
        finally
        {
            if (File.Exists(historyPath))
            {
                File.Delete(historyPath);
            }
        }
    }
}
