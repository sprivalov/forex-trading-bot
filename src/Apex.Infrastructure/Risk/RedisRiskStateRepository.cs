using System.Globalization;
using Apex.Application.Risk;
using Apex.Domain.Risk;
using StackExchange.Redis;

namespace Apex.Infrastructure.Risk;

public sealed class RedisRiskStateRepository : IRiskStateRepository
{
    private const string CasScript = """
        local snapshotKey = KEYS[1]
        local eventsKey = KEYS[2]
        local expectedVersion = ARGV[1]
        local snapshotPayload = ARGV[2]
        local eventPayload = ARGV[3]
        local existing = redis.call('GET', snapshotKey)
        if existing then
            local decoded = cjson.decode(existing)
            local currentVersion = tostring(decoded.version)
            if currentVersion ~= expectedVersion then
                return 0
            end
        else
            if expectedVersion ~= '0' then
                return 0
            end
        end
        redis.call('SET', snapshotKey, snapshotPayload)
        redis.call('RPUSH', eventsKey, eventPayload)
        return 1
        """;
    private const string ForceLockFallbackScript = """
        local snapshotKey = KEYS[1]
        local eventsKey = KEYS[2]
        local snapshotPayload = ARGV[1]
        local eventPayload = ARGV[2]
        redis.call('SET', snapshotKey, snapshotPayload)
        redis.call('RPUSH', eventsKey, eventPayload)
        return 1
        """;

    private readonly RedisRiskStateRepositoryOptions _options;
    private readonly TimeSpan _forceLockRetryDelay = TimeSpan.FromMilliseconds(20);
    private const int ForceLockMaxAttempts = 3;
    private readonly Lazy<Task<ConnectionMultiplexer>> _connectionFactory;

    public RedisRiskStateRepository(RedisRiskStateRepositoryOptions options)
    {
        _options = options;
        _connectionFactory = new Lazy<Task<ConnectionMultiplexer>>(CreateConnectionAsync);
    }

    public async ValueTask<RiskStateSnapshot?> GetAsync(string scopeKey, CancellationToken cancellationToken)
    {
        var db = await GetDatabaseAsync();
        var value = await db.StringGetAsync(BuildSnapshotKey(scopeKey));
        if (!value.HasValue)
        {
            return null;
        }

        return RiskStateJsonContract.DeserializeSnapshot(value.ToString());
    }

    public async ValueTask<bool> TryTransitionAsync(
        string scopeKey,
        long expectedVersion,
        RiskStateTransitionCommand transitionCommand,
        CancellationToken cancellationToken)
    {
        var db = await GetDatabaseAsync();
        var result = await db.ScriptEvaluateAsync(
            CasScript,
            [BuildSnapshotKey(scopeKey), BuildEventsKey(scopeKey)],
            [
                expectedVersion.ToString(CultureInfo.InvariantCulture),
                RiskStateJsonContract.SerializeSnapshot(transitionCommand.Snapshot),
                RiskStateJsonContract.SerializeTransitionEvent(transitionCommand.TransitionEvent)
            ]);
        return (long)result == 1;
    }

    public async ValueTask<IReadOnlyList<RiskStateTransitionEvent>> GetTransitionHistoryAsync(
        string scopeKey,
        int count,
        CancellationToken cancellationToken)
    {
        var db = await GetDatabaseAsync();
        var maxCount = Math.Max(1, Math.Min(count, 500));
        var values = await db.ListRangeAsync(BuildEventsKey(scopeKey), -maxCount, -1);
        var events = new List<RiskStateTransitionEvent>(values.Length);
        foreach (var value in values)
        {
            if (value.HasValue && RiskStateJsonContract.DeserializeTransitionEvent(value.ToString()) is { } evt)
            {
                events.Add(evt);
            }
        }

        events.Reverse();
        return events;
    }

    public async ValueTask ForceLockAsync(string scopeKey, RiskReasonCode reasonCode, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= ForceLockMaxAttempts; attempt++)
        {
            var snapshot = await GetAsync(scopeKey, cancellationToken)
                ?? BuildInitialSnapshot(scopeKey);
            var now = DateTime.UtcNow;
            var nextSnapshot = snapshot with
            {
                SystemState = RiskSystemState.Locked,
                LockReason = reasonCode,
                Version = snapshot.Version + 1,
                UpdatedAtUtc = now
            };
            var transitionEvent = BuildTransitionEvent(scopeKey, snapshot.SystemState, reasonCode, now, nextSnapshot);
            var transitioned = await TryTransitionAsync(scopeKey, snapshot.Version, new RiskStateTransitionCommand(nextSnapshot, transitionEvent), cancellationToken);
            if (transitioned)
            {
                return;
            }

            if (attempt < ForceLockMaxAttempts)
            {
                await Task.Delay(_forceLockRetryDelay, cancellationToken);
            }
        }

        await ForceLockWithoutCasAsync(scopeKey, reasonCode, cancellationToken);
    }

    private async Task ForceLockWithoutCasAsync(string scopeKey, RiskReasonCode reasonCode, CancellationToken cancellationToken)
    {
        var db = await GetDatabaseAsync();
        var snapshot = await GetAsync(scopeKey, cancellationToken) ?? BuildInitialSnapshot(scopeKey);
        var now = DateTime.UtcNow;
        var lockedSnapshot = snapshot with
        {
            SystemState = RiskSystemState.Locked,
            LockReason = reasonCode,
            Version = snapshot.Version + 1,
            UpdatedAtUtc = now
        };
        var transitionEvent = BuildTransitionEvent(scopeKey, snapshot.SystemState, reasonCode, now, lockedSnapshot);
        var result = await db.ScriptEvaluateAsync(
            ForceLockFallbackScript,
            [BuildSnapshotKey(scopeKey), BuildEventsKey(scopeKey)],
            [
                RiskStateJsonContract.SerializeSnapshot(lockedSnapshot),
                RiskStateJsonContract.SerializeTransitionEvent(transitionEvent)
            ]);
        if ((long)result != 1)
        {
            throw new InvalidOperationException($"Force-lock fallback failed for scope '{scopeKey}'.");
        }
    }

    private Task<IDatabase> GetDatabaseAsync()
        => _connectionFactory.Value.ContinueWith(t => t.Result.GetDatabase());

    private async Task<ConnectionMultiplexer> CreateConnectionAsync()
    {
        var config = new ConfigurationOptions
        {
            AbortOnConnectFail = false,
            ConnectRetry = 3,
            ConnectTimeout = _options.ConnectTimeoutMs,
            Ssl = _options.UseTls,
            SslHost = _options.UseTls ? _options.Host : null
        };
        config.EndPoints.Add(_options.Host, _options.Port);
        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            config.User = _options.Username;
        }

        if (!string.IsNullOrWhiteSpace(_options.Password))
        {
            config.Password = _options.Password;
        }

        if (_options.UseTls && _options.AllowInvalidServerCertificate)
        {
            config.CertificateValidation += (_, _, _, _) => true;
        }

        return await ConnectionMultiplexer.ConnectAsync(config);
    }

    private static RiskStateSnapshot BuildInitialSnapshot(string scopeKey)
        => new(
            ScopeKey: scopeKey,
            SystemState: RiskSystemState.Active,
            DailyLoss: 0m,
            StartingDailyBalance: 0m,
            MonthlyProfit: 0m,
            StartingMonthlyBalance: 0m,
            EffectiveMaxRiskPct: RiskDefaults.NormalMaxRiskPct,
            Version: 0,
            UpdatedAtUtc: DateTime.UtcNow,
            LockReason: null);

    private static RiskStateTransitionEvent BuildTransitionEvent(
        string scopeKey,
        RiskSystemState fromState,
        RiskReasonCode reasonCode,
        DateTime now,
        RiskStateSnapshot snapshot)
        => new(
            EventId: Guid.NewGuid().ToString("N"),
            ScopeKey: scopeKey,
            FromState: fromState,
            ToState: RiskSystemState.Locked,
            ReasonCode: reasonCode,
            InputHash: RiskTransitionHashBuilder.Compute(snapshot, reasonCode),
            CreatedAtUtc: now);

    private static string BuildSnapshotKey(string scopeKey) => $"sentinel:risk:v1:snapshot:{scopeKey}";

    private static string BuildEventsKey(string scopeKey) => $"sentinel:risk:v1:events:{scopeKey}";
}

public sealed record RedisRiskStateRepositoryOptions(
    string Host,
    int Port,
    int ConnectTimeoutMs,
    bool UseTls,
    bool AllowInvalidServerCertificate,
    string? Username,
    string? Password);
