using Apex.Application.Shutdown;
using Apex.Infrastructure.Fix;

namespace Apex.Application.Tests;

public sealed class NullFixSessionManagerTests
{
    [Fact]
    public void NullFixSessionManager_ReportsHealthy()
    {
        var sut = new NullFixSessionManager();

        Assert.True(sut.IsConnected);
        var snapshot = sut.GetHealthSnapshot();
        Assert.True(snapshot.TradeConnected);
        Assert.False(snapshot.TradeCircuitOpen);
        Assert.Equal(0, snapshot.ReconnectAttempts);
        Assert.Equal(0, snapshot.DroppedExecutionEvents);
    }

    [Fact]
    public async Task NullFixSessionManager_StartAsync_Completes()
    {
        var sut = new NullFixSessionManager();

        await sut.StartAsync(CancellationToken.None);

        Assert.True(sut.IsConnected);
    }

    [Fact]
    public async Task NullFixSessionManager_LogoutAsync_Completes()
    {
        var sut = new NullFixSessionManager();

        await sut.LogoutAsync(CancellationToken.None);

        Assert.True(sut.IsConnected);
    }
}
