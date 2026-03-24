using Apex.Application.Ports;
using QuickFix;
using QuickFix.Fields;
using QuickFix.Logger;
using QuickFix.Store;
using QuickFix.Transport;
using Microsoft.Extensions.Logging;
using System.Threading.Channels;
using System.Collections.Concurrent;

namespace Apex.Infrastructure.Fix;

public sealed partial class QuickFixTradeSessionHost : IFixTradeSessionClient, IApplication, IDisposable
{
    private readonly ILogger<QuickFixTradeSessionHost> _logger;
    private readonly ITradingExecutionSink _executionSink;
    private readonly Func<string?>? _getLogonPassword;
    private readonly Channel<TradingExecutionEvent> _executionChannel;
    private readonly int _maxReconnectAttempts;
    private readonly int _initialReconnectBackoffMs;
    private readonly CancellationTokenSource _publishCancellation = new();
    private readonly Task _publishWorker;
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<string, DateTime> _inflightOrders = new(StringComparer.Ordinal);
    private const int MaxInflightOrders = 10_000;
    private static readonly TimeSpan InflightStaleThreshold = TimeSpan.FromHours(1);
    private IInitiator? _initiator;
    private SessionID? _activeSession;
    private TaskCompletionSource<bool> _logonSignal = NewLogonSignal();
    private volatile bool _isConnected;
    private volatile int _reconnectAttempts;
    private volatile bool _isCircuitOpen;
    private volatile int _droppedExecutionEvents;

    public QuickFixTradeSessionHost(
        string configPath,
        int maxReconnectAttempts,
        int initialReconnectBackoffMs,
        ITradingExecutionSink executionSink,
        ILogger<QuickFixTradeSessionHost> logger,
        Func<string?>? getLogonPassword = null)
    {
        _logger = logger;
        _getLogonPassword = getLogonPassword;
        _maxReconnectAttempts = Math.Max(1, maxReconnectAttempts);
        _initialReconnectBackoffMs = Math.Max(100, initialReconnectBackoffMs);
        _executionSink = executionSink;
        var settings = new SessionSettings(configPath);
        var storeFactory = new FileStoreFactory(settings);
        var logFactory = new FileLogFactory(settings);
        var messageFactory = new DefaultMessageFactory();
        _initiator = new SocketInitiator(this, storeFactory, settings, logFactory, messageFactory);
        _executionChannel = Channel.CreateBounded<TradingExecutionEvent>(new BoundedChannelOptions(1024)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });
        _publishWorker = Task.Run(PublishLoopAsync);
    }

    public bool IsConnected => _isConnected;
    public int ReconnectAttempts => _reconnectAttempts;
    public bool IsCircuitOpen => _isCircuitOpen;
    public int DroppedExecutionEvents => _droppedExecutionEvents;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_isCircuitOpen)
        {
            throw new TradingGatewayUnavailableException("fix_circuit_open", "FIX trade session circuit is open.");
        }

        if (_isConnected)
        {
            return;
        }

        lock (_gate)
        {
            _logonSignal = NewLogonSignal();
        }

        _initiator?.Start();
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(2));
            await _logonSignal.Task.WaitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            RegisterReconnectFailure();
            throw new TradingGatewayUnavailableException("fix_logon_timeout", "FIX trade session logon timed out.");
        }
    }

    public Task SendNewOrderSingleAsync(TradingOrderIntent intent, CancellationToken cancellationToken)
    {
        if (!_isConnected || _activeSession is null)
        {
            throw new TradingGatewayUnavailableException("fix_disconnected", "FIX session is disconnected. Order submission is rejected.");
        }

        if (_isCircuitOpen)
        {
            throw new TradingGatewayUnavailableException("fix_circuit_open", "FIX session reconnect circuit is open. Order submission is rejected.");
        }

        var side = intent.Quantity >= 0m ? new Side(Side.BUY) : new Side(Side.SELL);
        var quantity = Math.Abs(intent.Quantity);
        var orderType = intent.LimitPrice.HasValue ? new OrdType(OrdType.LIMIT) : new OrdType(OrdType.MARKET);
        var order = new QuickFix.FIX44.NewOrderSingle(
            new ClOrdID(intent.ClientOrderId),
            new Symbol(intent.Symbol),
            side,
            new TransactTime(DateTime.UtcNow),
            orderType);
        order.Set(new OrderQty(quantity));
        if (intent.LimitPrice.HasValue)
        {
            order.Set(new Price(intent.LimitPrice.Value));
        }

        Session.SendToTarget(order, _activeSession);
        EvictInflightIfNeeded();
        _inflightOrders[intent.ClientOrderId] = DateTime.UtcNow;
        return Task.CompletedTask;
    }

    public Task LogoutAsync(CancellationToken cancellationToken)
    {
        _initiator?.Stop(true);
        _isConnected = false;
        return Task.CompletedTask;
    }

    public void OnCreate(SessionID sessionId)
    {
        _logger.LogInformation("FIX session created: {SessionId}", sessionId);
    }

    public void OnLogon(SessionID sessionId)
    {
        _activeSession = sessionId;
        _isConnected = true;
        _reconnectAttempts = 0;
        _isCircuitOpen = false;
        _logger.LogInformation("FIX session logon: {SessionId}", sessionId);
        _logonSignal.TrySetResult(true);
    }

    public void OnLogout(SessionID sessionId)
    {
        _isConnected = false;
        _inflightOrders.Clear();
        RegisterReconnectFailure();
        _logger.LogWarning("FIX session logout: {SessionId}", sessionId);
    }

    public void ToAdmin(QuickFix.Message message, SessionID sessionId)
    {
        if (message.Header.GetString(Tags.MsgType) == MsgType.LOGON)
        {
            var password = _getLogonPassword?.Invoke();
            if (!string.IsNullOrWhiteSpace(password))
            {
                message.SetField(new Password(password));
            }
            _logger.LogDebug(
                "Outbound FIX admin logon message: {SessionId} {SanitizedMessage}",
                sessionId,
                FixSensitiveTagMasker.Mask(message.ToString()));
        }
    }

    public void ToApp(QuickFix.Message message, SessionID sessionId)
    {
    }

    public void FromAdmin(QuickFix.Message message, SessionID sessionId)
    {
    }

    public void FromApp(QuickFix.Message message, SessionID sessionId)
    {
        if (message.Header.GetString(Tags.MsgType) == MsgType.EXECUTION_REPORT)
        {
            var eventStatus = MapExecutionStatus(message);
            var evt = new TradingExecutionEvent(
                message.IsSetField(Tags.ClOrdID) ? message.GetString(Tags.ClOrdID) : "unknown",
                message.IsSetField(Tags.Symbol) ? message.GetString(Tags.Symbol) : "unknown",
                eventStatus,
                message.IsSetField(Tags.LastPx) ? message.GetDecimal(Tags.LastPx) : null,
                message.IsSetField(Tags.LastQty) ? message.GetDecimal(Tags.LastQty) : null,
                message.IsSetField(Tags.ExecID) ? message.GetString(Tags.ExecID) : null,
                message.IsSetField(Tags.TransactTime) ? message.GetDateTime(Tags.TransactTime).ToUniversalTime() : DateTime.UtcNow,
                message.IsSetField(Tags.Text) ? message.GetString(Tags.Text) : null);
            if (_inflightOrders.TryGetValue(evt.ClientOrderId, out var submittedAtUtc))
            {
                var roundTripMs = (evt.EventTimeUtc - submittedAtUtc).TotalMilliseconds;
                _logger.LogInformation(
                    "FIX execution correlation: clientOrderId={ClientOrderId}, status={Status}, roundTripMs={RoundTripMs}",
                    evt.ClientOrderId,
                    evt.Status,
                    roundTripMs);
            }
            PublishExecutionEventSafely(evt);
            if (evt.Status is TradingOrderStatus.Filled or TradingOrderStatus.Cancelled or TradingOrderStatus.Rejected)
            {
                _inflightOrders.TryRemove(evt.ClientOrderId, out _);
            }
            return;
        }

        if (message.Header.GetString(Tags.MsgType) is MsgType.REJECT or MsgType.BUSINESS_MESSAGE_REJECT)
        {
            var reason = message.IsSetField(Tags.Text) ? message.GetString(Tags.Text) : "fix_reject";
            var reasonCode = message.Header.GetString(Tags.MsgType) == MsgType.BUSINESS_MESSAGE_REJECT
                ? "fix_business_reject"
                : "fix_session_reject";
            var clientOrderId = message.IsSetField(Tags.ClOrdID) ? message.GetString(Tags.ClOrdID) : "unknown";
            var symbol = message.IsSetField(Tags.Symbol) ? message.GetString(Tags.Symbol) : "unknown";
            var evt = new TradingExecutionEvent(
                clientOrderId,
                symbol,
                TradingOrderStatus.Rejected,
                null,
                null,
                null,
                DateTime.UtcNow,
                reason,
                reasonCode);
            PublishExecutionEventSafely(evt);
        }
    }

    public void Dispose()
    {
        _publishCancellation.Cancel();
        _executionChannel.Writer.TryComplete();
        try
        {
            _publishWorker.GetAwaiter().GetResult();
        }
        catch
        {
            // Swallow on dispose; failures are logged in the publish loop.
        }
        _initiator?.Dispose();
        _initiator = null;
        _publishCancellation.Dispose();
    }

}
