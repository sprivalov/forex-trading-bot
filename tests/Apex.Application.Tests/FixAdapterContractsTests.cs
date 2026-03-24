using Apex.Application.Admin;
using Apex.Application.Ports;
using Apex.Infrastructure.Fix;

namespace Apex.Application.Tests;

public sealed class FixAdapterContractsTests
{
    [Fact]
    public async Task SubmitOrderAsync_ForwardsOrderToFixSessionClient()
    {
        var fake = new FakeFixTradeSessionClient();
        var adapter = new PepperstoneFixAdapter(fake);
        var intent = new TradingOrderIntent("cl-1", "EURUSD", 1m, 1.10010m);

        await adapter.SubmitOrderAsync(intent, CancellationToken.None);

        Assert.NotNull(fake.LastIntent);
        Assert.Equal("cl-1", fake.LastIntent!.ClientOrderId);
        Assert.Equal("EURUSD", fake.LastIntent.Symbol);
    }

    [Fact]
    public async Task CancelAllAndShutdownHandler_DelegatesToExecutor()
    {
        var expected = new CancelAllAndShutdownResult(true, "emergency_lock", DateTime.UtcNow);
        var handler = new CancelAllAndShutdownHandler(new FakeKillSwitchExecutor(expected));

        var actual = await handler.Handle(
            new CancelAllAndShutdownCommand("acct:test", "tester", "emergency_lock", "corr-1", DateTime.UtcNow),
            CancellationToken.None);

        Assert.True(actual.Accepted);
        Assert.Equal(expected.ReasonCode, actual.ReasonCode);
    }

    private sealed class FakeFixTradeSessionClient : IFixTradeSessionClient
    {
        public TradingOrderIntent? LastIntent { get; private set; }
        public bool IsConnected => true;
        public int ReconnectAttempts => 0;
        public bool IsCircuitOpen => false;
        public int DroppedExecutionEvents => 0;
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task LogoutAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendNewOrderSingleAsync(TradingOrderIntent intent, CancellationToken cancellationToken)
        {
            LastIntent = intent;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeKillSwitchExecutor : ICancelAllAndShutdownExecutor
    {
        private readonly CancelAllAndShutdownResult _result;

        public FakeKillSwitchExecutor(CancelAllAndShutdownResult result)
        {
            _result = result;
        }

        public Task<CancelAllAndShutdownResult> ExecuteAsync(CancelAllAndShutdownCommand command, CancellationToken cancellationToken)
            => Task.FromResult(_result);
    }
}
