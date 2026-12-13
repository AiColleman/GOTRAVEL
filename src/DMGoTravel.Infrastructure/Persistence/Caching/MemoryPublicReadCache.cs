using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using DMGoTravel.Application.Common.Interfaces;

namespace DMGoTravel.Infrastructure.Persistence.Caching;

public sealed class MemoryEpochTracker
{
    private long _catalogEpoch;
    private long _mobilityEpoch;
    private long _hotelsEpoch;

    public long GetEpoch(string scope) => scope switch
    {
        "catalog" => Interlocked.Read(ref _catalogEpoch),
        "mobility" => Interlocked.Read(ref _mobilityEpoch),
        "hotels" => Interlocked.Read(ref _hotelsEpoch),
        _ => 0
    };

    public IReadOnlyDictionary<string, long> Snapshot() => new Dictionary<string, long>
    {
        ["catalog"] = GetEpoch("catalog"),
        ["hotels"] = GetEpoch("hotels"),
        ["mobility"] = GetEpoch("mobility")
    };

    public void IncrementCatalog() => Interlocked.Increment(ref _catalogEpoch);
    public void IncrementMobility() => Interlocked.Increment(ref _mobilityEpoch);
    public void IncrementHotels() => Interlocked.Increment(ref _hotelsEpoch);
}

public sealed class MemoryPublicReadCache : IPublicReadCache
{
    private readonly IMemoryCache _cache;
    private readonly MemoryEpochTracker _epochs;
    private readonly RedisCacheOptions _options;
    private readonly CacheMetricsTracker? _metrics;

    public MemoryPublicReadCache(
        IMemoryCache cache,
        MemoryEpochTracker epochs,
        IOptions<RedisCacheOptions> options,
        CacheMetricsTracker? metrics = null)
    {
        _cache = cache;
        _epochs = epochs;
        _options = options.Value;
        _metrics = metrics;
    }

    public Task<T?> GetAsync<T>(string scope, string keySuffix, CancellationToken cancellationToken = default)
        where T : class
    {
        if (!_options.Enabled || _options.TtlSeconds <= 0)
        {
            return Task.FromResult<T?>(null);
        }

        var key = BuildKey(scope, keySuffix);
        if (_cache.TryGetValue<T>(key, out var value) && value is not null)
        {
            _metrics?.RecordHit();
            return Task.FromResult<T?>(value);
        }

        _metrics?.RecordMiss();
        return Task.FromResult<T?>(null);
    }

    public Task SetAsync<T>(string scope, string keySuffix, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
        where T : class
    {
        if (!_options.Enabled || _options.TtlSeconds <= 0)
        {
            return Task.CompletedTask;
        }

        var effectiveTtl = ttl ?? TimeSpan.FromSeconds(_options.TtlSeconds);
        if (effectiveTtl <= TimeSpan.Zero)
        {
            return Task.CompletedTask;
        }

        var key = BuildKey(scope, keySuffix);
        _cache.Set(key, value, effectiveTtl);
        _metrics?.RecordWrite();
        return Task.CompletedTask;
    }

    private string BuildKey(string scope, string keySuffix)
    {
        var epoch = _epochs.GetEpoch(scope);
        return $"{_options.NormalizedPrefix}{scope}:e{epoch}:{keySuffix}";
    }
}
