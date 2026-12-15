using System.Text.Json;
using DMGoTravel.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace DMGoTravel.Infrastructure.Persistence.Caching;

public sealed class RedisConnectionProvider : IDisposable
{
    private readonly RedisCacheOptions _options;
    private readonly ILogger<RedisConnectionProvider> _logger;
    private readonly object _sync = new();
    private IConnectionMultiplexer? _multiplexer;
    private bool _disposed;

    public RedisConnectionProvider(
        IOptions<RedisCacheOptions> options,
        ILogger<RedisConnectionProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public IDatabase? TryGetDatabase()
    {
        if (_disposed || string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            return null;
        }

        var mux = GetOrCreateMultiplexer();
        if (mux is null || !mux.IsConnected)
        {
            return null;
        }

        return mux.GetDatabase();
    }

    public async Task<bool> PingAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            return false;
        }

        try
        {
            var mux = GetOrCreateMultiplexer();
            if (mux is null || !mux.IsConnected)
            {
                return false;
            }

            var db = mux.GetDatabase();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(Math.Max(50, _options.OperationTimeoutMs));
            await db.PingAsync().WaitAsync(cts.Token);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Sondeo de salud Redis falló en modo fail-open.");
            return false;
        }
    }

    private IConnectionMultiplexer? GetOrCreateMultiplexer()
    {
        if (_multiplexer is not null)
        {
            return _multiplexer;
        }

        lock (_sync)
        {
            if (_multiplexer is not null)
            {
                return _multiplexer;
            }

            try
            {
                var timeoutMs = Math.Clamp(_options.OperationTimeoutMs, 50, 5000);
                var config = ConfigurationOptions.Parse(_options.ConnectionString, ignoreUnknown: true);
                config.AbortOnConnectFail = false;
                // El handshake TCP inicial (especialmente con resolución localhost IPv6/IPv4 en Windows,
                // donde [::1] tarda >2000 ms en rechazarse antes del fallback a 127.0.0.1) necesita margen suficiente;
                // las lecturas/escrituras siguen acotadas por OperationTimeoutMs (200 ms).
                config.ConnectTimeout = Math.Max(5000, timeoutMs);
                config.SyncTimeout = timeoutMs;
                config.AsyncTimeout = timeoutMs;
                config.ConnectRetry = 2;

                _multiplexer = ConnectionMultiplexer.Connect(config);
                return _multiplexer;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "No se pudo inicializar ConnectionMultiplexer de Redis ({Prefix}). Operando en modo fail-open.",
                    _options.NormalizedPrefix);
                return null;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _multiplexer?.Dispose();
    }
}

public sealed class RedisPublicReadCache : IPublicReadCache
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RedisConnectionProvider _connectionProvider;
    private readonly RedisCacheOptions _options;
    private readonly ILogger<RedisPublicReadCache> _logger;
    private readonly CacheMetricsTracker? _metrics;

    public RedisPublicReadCache(
        RedisConnectionProvider connectionProvider,
        IOptions<RedisCacheOptions> options,
        ILogger<RedisPublicReadCache> logger,
        CacheMetricsTracker? metrics = null)
    {
        _connectionProvider = connectionProvider;
        _options = options.Value;
        _logger = logger;
        _metrics = metrics;
    }

    public async Task<T?> GetAsync<T>(string scope, string keySuffix, CancellationToken cancellationToken = default)
        where T : class
    {
        if (!_options.Enabled || _options.TtlSeconds <= 0)
        {
            return null;
        }

        var db = _connectionProvider.TryGetDatabase();
        if (db is null)
        {
            _metrics?.RecordFallback();
            return null;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(Math.Clamp(_options.OperationTimeoutMs, 50, 5000));

            var epoch = await GetEpochAsync(db, scope, cts.Token);
            var key = BuildEntryKey(scope, epoch, keySuffix);
            var raw = await db.StringGetAsync(key).WaitAsync(cts.Token);
            if (raw.IsNullOrEmpty)
            {
                _metrics?.RecordMiss();
                return null;
            }

            var deserialized = JsonSerializer.Deserialize<T>((string)raw!, JsonOptions);
            if (deserialized is not null)
            {
                _metrics?.RecordHit();
            }
            else
            {
                _metrics?.RecordMiss();
            }

            return deserialized;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _metrics?.RecordFallback();
            _logger.LogWarning(
                ex,
                "Lectura Redis falló para scope '{Scope}' ({KeySuffix}). Degradando fail-open a PostgreSQL.",
                scope,
                keySuffix);
            return null;
        }
    }

    public async Task SetAsync<T>(string scope, string keySuffix, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
        where T : class
    {
        if (!_options.Enabled || _options.TtlSeconds <= 0)
        {
            return;
        }

        var effectiveTtl = ttl ?? TimeSpan.FromSeconds(_options.TtlSeconds);
        if (effectiveTtl <= TimeSpan.Zero)
        {
            return;
        }

        var db = _connectionProvider.TryGetDatabase();
        if (db is null)
        {
            _metrics?.RecordFallback();
            return;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(Math.Clamp(_options.OperationTimeoutMs, 50, 5000));

            var epoch = await GetEpochAsync(db, scope, cts.Token);
            var key = BuildEntryKey(scope, epoch, keySuffix);
            var payload = JsonSerializer.Serialize(value, JsonOptions);
            await db.StringSetAsync(key, payload, effectiveTtl).WaitAsync(cts.Token);
            _metrics?.RecordWrite();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _metrics?.RecordFallback();
            _logger.LogWarning(
                ex,
                "Escritura Redis falló para scope '{Scope}' ({KeySuffix}). Continuando en modo fail-open.",
                scope,
                keySuffix);
        }
    }

    public async Task<IReadOnlyDictionary<string, long>?> TryReadEpochsAsync(CancellationToken cancellationToken = default)
    {
        var db = _connectionProvider.TryGetDatabase();
        if (db is null)
        {
            return null;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(Math.Clamp(_options.OperationTimeoutMs, 50, 5000));

            var scopes = new[] { "catalog", "hotels", "mobility" };
            var result = new Dictionary<string, long>(scopes.Length);
            foreach (var scope in scopes)
            {
                result[scope] = await GetEpochAsync(db, scope, cts.Token);
            }

            return result;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    internal static string BuildEpochKey(string normalizedPrefix, string scope) =>
        $"{normalizedPrefix}{scope}:epoch";

    private string BuildEntryKey(string scope, long epoch, string keySuffix) =>
        $"{_options.NormalizedPrefix}{scope}:e{epoch}:{keySuffix}";

    private async Task<long> GetEpochAsync(IDatabase db, string scope, CancellationToken cancellationToken)
    {
        var epochKey = BuildEpochKey(_options.NormalizedPrefix, scope);
        var val = await db.StringGetAsync(epochKey).WaitAsync(cancellationToken);
        return val.HasValue && val.TryParse(out long parsed) ? parsed : 0L;
    }
}

public sealed class RedisCacheInvalidator : ICacheInvalidator
{
    private readonly RedisConnectionProvider _connectionProvider;
    private readonly MemoryCacheInvalidator _localInvalidator;
    private readonly RedisCacheOptions _options;
    private readonly ILogger<RedisCacheInvalidator> _logger;

    public RedisCacheInvalidator(
        RedisConnectionProvider connectionProvider,
        MemoryCacheInvalidator localInvalidator,
        IOptions<RedisCacheOptions> options,
        ILogger<RedisCacheInvalidator> logger)
    {
        _connectionProvider = connectionProvider;
        _localInvalidator = localInvalidator;
        _options = options.Value;
        _logger = logger;
    }

    public void InvalidateCatalog()
    {
        // _localInvalidator ya incrementa CacheMetricsTracker.RecordInvalidation()
        _localInvalidator.InvalidateCatalog();
        IncrementEpochFailOpen("catalog");
    }

    public void InvalidateMobility()
    {
        _localInvalidator.InvalidateMobility();
        IncrementEpochFailOpen("mobility");
    }

    public void InvalidateHotels()
    {
        _localInvalidator.InvalidateHotels();
        IncrementEpochFailOpen("hotels");
    }

    private void IncrementEpochFailOpen(string scope)
    {
        var db = _connectionProvider.TryGetDatabase();
        if (db is null)
        {
            return;
        }

        try
        {
            var epochKey = RedisPublicReadCache.BuildEpochKey(_options.NormalizedPrefix, scope);
            db.StringIncrement(epochKey);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Invalidación Redis falló para scope '{Scope}'. Continuando fail-open sin abortar la transacción confirmada.",
                scope);
        }
    }
}
