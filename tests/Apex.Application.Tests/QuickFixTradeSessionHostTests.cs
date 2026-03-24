using Apex.Application.Ports;
using Apex.Infrastructure.Fix;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuickFix;
using QuickFix.Fields;

namespace Apex.Application.Tests;

public sealed class QuickFixTradeSessionHostTests
{
    [Fact]
    public void ToAdmin_DoesNotMutateLogonPasswordField()
    {
        var configPath = CreateTempFixConfig();
        var host = new QuickFixTradeSessionHost(
            configPath,
            maxReconnectAttempts: 3,
            initialReconnectBackoffMs: 200,
            new NullTradingExecutionSink(),
            NullLogger<QuickFixTradeSessionHost>.Instance);
        var message = new Message();
        message.Header.SetField(new MsgType(MsgType.LOGON));
        message.SetField(new Password("sensitive"));

        host.ToAdmin(message, new SessionID("FIX.4.4", "SENDER", "TARGET"));

        Assert.Equal("sensitive", message.GetString(Tags.Password));
    }

    [Fact]
    public void ToAdmin_MasksSensitiveValuesInLogOutput()
    {
        var logger = new CollectingLogger<QuickFixTradeSessionHost>();
        var host = new QuickFixTradeSessionHost(
            CreateTempFixConfig(),
            maxReconnectAttempts: 2,
            initialReconnectBackoffMs: 200,
            new NullTradingExecutionSink(),
            logger);
        var message = new Message();
        message.Header.SetField(new MsgType(MsgType.LOGON));
        message.SetField(new Password("super-secret-password"));
        message.SetField(new StringField(Tags.RawData, "raw-fix-secret"));

        host.ToAdmin(message, new SessionID("FIX.4.4", "SENDER", "TARGET"));

        var logPayload = string.Join("\n", logger.Messages);
        Assert.DoesNotContain("super-secret-password", logPayload, StringComparison.Ordinal);
        Assert.DoesNotContain("raw-fix-secret", logPayload, StringComparison.Ordinal);
    }

    [Fact]
    public void SendNewOrderSingleAsync_ThrowsDomainException_WhenDisconnected()
    {
        var host = new QuickFixTradeSessionHost(
            CreateTempFixConfig(),
            maxReconnectAttempts: 2,
            initialReconnectBackoffMs: 200,
            new NullTradingExecutionSink(),
            NullLogger<QuickFixTradeSessionHost>.Instance);

        var ex = Assert.Throws<TradingGatewayUnavailableException>(() =>
            host.SendNewOrderSingleAsync(
                new TradingOrderIntent("cid-1", "EURUSD", 1m, null),
                CancellationToken.None).GetAwaiter().GetResult());

        Assert.Equal("fix_disconnected", ex.ReasonCode);
    }

    [Fact]
    public async Task FromApp_MapsBusinessRejectReasonCode()
    {
        var sink = new CollectingExecutionSink();
        var host = new QuickFixTradeSessionHost(
            CreateTempFixConfig(),
            maxReconnectAttempts: 2,
            initialReconnectBackoffMs: 200,
            sink,
            NullLogger<QuickFixTradeSessionHost>.Instance);
        var message = new Message();
        message.Header.SetField(new MsgType(MsgType.BUSINESS_MESSAGE_REJECT));
        message.SetField(new ClOrdID("cid-reject"));
        message.SetField(new Symbol("EURUSD"));
        message.SetField(new Text("broker rejected"));

        host.FromApp(message, new SessionID("FIX.4.4", "SENDER", "TARGET"));
        await Task.Delay(30);

        Assert.Contains(sink.Events, e => e.ClientOrderId == "cid-reject" && e.RejectionCode == "fix_business_reject");
    }

    [Fact]
    public async Task StartAsync_DoesNotIncreaseReconnectAttempts_WhenCallerCancels()
    {
        var host = new QuickFixTradeSessionHost(
            CreateTempFixConfig(),
            maxReconnectAttempts: 1,
            initialReconnectBackoffMs: 200,
            new NullTradingExecutionSink(),
            NullLogger<QuickFixTradeSessionHost>.Instance);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => host.StartAsync(cts.Token));

        Assert.Equal(0, host.ReconnectAttempts);
        Assert.False(host.IsCircuitOpen);
    }

    private static string CreateTempFixConfig()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fix-{Guid.NewGuid():N}.cfg");
        File.WriteAllText(path,
            """
            [DEFAULT]
            ConnectionType=initiator
            StartTime=00:00:00
            EndTime=00:00:00
            HeartBtInt=30
            UseDataDictionary=N
            SocketConnectHost=127.0.0.1
            SocketConnectPort=5201
            FileStorePath=store
            FileLogPath=log

            [SESSION]
            BeginString=FIX.4.4
            SenderCompID=SENDER
            TargetCompID=TARGET
            """);
        return path;
    }

    private sealed class CollectingExecutionSink : ITradingExecutionSink
    {
        public List<TradingExecutionEvent> Events { get; } = [];

        public ValueTask PublishAsync(TradingExecutionEvent executionEvent, CancellationToken cancellationToken)
        {
            Events.Add(executionEvent);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class CollectingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();
        public void Dispose() { }
    }
}
