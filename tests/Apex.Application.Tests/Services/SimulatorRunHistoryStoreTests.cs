using Apex.Admin.Services;

namespace Apex.Application.Tests.Services;

public sealed class SimulatorRunHistoryStoreTests
{
    [Fact]
    public void Record_StoresAndReturnsEntry()
    {
        var store = new SimulatorRunHistoryStore();
        store.Record(1000, 500000, "abc123", "Deterministic");

        var history = store.GetRecent();
        Assert.Single(history);
        Assert.Equal(1, history[0].RunNumber);
        Assert.Equal(1000, history[0].TickCount);
        Assert.Equal("abc123", history[0].OutputHash);
    }

    [Fact]
    public void Record_MaintainsDescendingOrder()
    {
        var store = new SimulatorRunHistoryStore();
        store.Record(100, 100000, "first", "Deterministic");
        store.Record(200, 200000, "second", "Deterministic");
        store.Record(300, 300000, "third", "Deterministic");

        var history = store.GetRecent();
        Assert.Equal(3, history.Count);
        Assert.Equal(3, history[0].RunNumber);
        Assert.Equal(2, history[1].RunNumber);
        Assert.Equal(1, history[2].RunNumber);
    }

    [Fact]
    public void Record_EnforcesMaxEntries()
    {
        var store = new SimulatorRunHistoryStore();
        for (var i = 0; i < 25; i++)
            store.Record(i * 10, i * 1000, $"hash-{i}", "Deterministic");

        var history = store.GetRecent(20);
        Assert.Equal(20, history.Count);
        Assert.Equal(25, history[0].RunNumber);
    }

    [Fact]
    public void GetRecent_RespectsCount()
    {
        var store = new SimulatorRunHistoryStore();
        for (var i = 0; i < 10; i++)
            store.Record(100, 100000, $"hash-{i}", "Deterministic");

        var history = store.GetRecent(3);
        Assert.Equal(3, history.Count);
    }
}
