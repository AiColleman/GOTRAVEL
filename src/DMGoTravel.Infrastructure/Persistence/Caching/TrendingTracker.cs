using System.Collections.Concurrent;
using DMGoTravel.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace DMGoTravel.Infrastructure.Persistence.Caching;

public sealed class MemoryTrendingTracker : ITrendingTracker
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, double>> _scores =
        new(StringComparer.OrdinalIgnoreCase);

    public Task RecordScoreAsync(
        string scope,
        Guid publicId,
        double delta = 1.0,
        CancellationToken cancellationToken = default)
    {
        if (publicId == Guid.Empty || delta <= 0)
        {
            return Task.CompletedTask;
        }

        var bucket = _scores.GetOrAdd(scope, _ => new ConcurrentDictionary<Guid, double>());
        bucket.AddOrUpdate(publicId, delta, (_, current) => current + delta);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TrendingEntryDto>> GetTopAsync(
        string scope,
        int topN = 6,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(topN, 1, 24);
        if (!_scores.TryGetValue(scope, out var bucket) || bucket.IsEmpty)
        {
            return Task.FromResult<IReadOnlyList<TrendingEntryDto>>([]);
        }

        var ranked = bucket
            .Where(kv => kv.Value > 0)
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key)
            .Take(clamped)
            .Select((kv, idx) => new TrendingEntryDto(kv.Key, Math.Round(kv.Value, 2), idx + 1))
            .ToList();

        return Task.FromResult<IReadOnlyList<TrendingEntryDto>>(ranked);
    }

    public void Clear() => _scores.Clear();
}

/// <summary>
/// Ranking en tiempo real sobre Sorted Sets (ZSET) de Redis con degradación fail-open hacia memoria local (RP06).
/// Solo almacena identificadores públicos descriptivos y puntajes de popularidad, jamás cupos ni estado financiero.
/// </summary>
public sealed class RedisTrendingTracker : ITrendingTracker
{
    private static readonly TimeSpan TrendingKeyTtl = TimeSpan.FromDays(7);

    private readonly RedisConnectionProvider _connectionProvider;
    private readonly MemoryTrendingTracker _localFallback;
    private readonly IOptions<RedisCacheOptions> _options;
    private readonly ILogger<RedisTrendingTracker> _logger;

    public RedisTrendingTracker(
        RedisConnectionProvider connectionProvider,
        MemoryTrendingTracker localFallback,
        IOptions<RedisCacheOptions> options,
        ILogger<RedisTrendingTracker> logger)
    {
        _connectionProvider = connectionProvider;
        _localFallback = localFallback;
        _options = options;
        _logger = logger;
    }

    public async Task RecordScoreAsync(
        string scope,
        Guid publicId,
        double delta = 1.0,
        CancellationToken cancellationToken = default)
    {
        if (publicId == Guid.Empty || delta <= 0)
        {
            return;
        }

        await _localFallback.RecordScoreAsync(scope, publicId, delta, cancellationToken);

        var opts = _options.Value;
        var db = _connectionProvider.TryGetDatabase();
        if (db is null)
        {
            return;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(Math.Clamp(opts.OperationTimeoutMs, 50, 5000));

            var zsetKey = BuildZSetKey(opts.NormalizedPrefix, scope);
            await db.SortedSetIncrementAsync(zsetKey, publicId.ToString("D"), delta).WaitAsync(cts.Token);
            await db.KeyExpireAsync(zsetKey, TrendingKeyTtl, ExpireWhen.HasNoExpiry).WaitAsync(cts.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                ex,
                "Incremento ZINCRBY de trending en Redis falló para scope '{Scope}'. Continuando fail-open.",
                scope);
        }
    }

    public async Task<IReadOnlyList<TrendingEntryDto>> GetTopAsync(
        string scope,
        int topN = 6,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(topN, 1, 24);
        var opts = _options.Value;
        var db = _connectionProvider.TryGetDatabase();
        if (db is null)
        {
            return await _localFallback.GetTopAsync(scope, clamped, cancellationToken);
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(Math.Clamp(opts.OperationTimeoutMs, 50, 5000));

            var zsetKey = BuildZSetKey(opts.NormalizedPrefix, scope);
            var entries = await db.SortedSetRangeByRankWithScoresAsync(
                zsetKey,
                start: 0,
                stop: clamped - 1,
                order: Order.Descending).WaitAsync(cts.Token);

            var result = new List<TrendingEntryDto>(entries.Length);
            var rank = 1;
            foreach (var entry in entries)
            {
                if (entry.Element.HasValue &&
                    Guid.TryParse((string)entry.Element!, out var id) &&
                    entry.Score > 0)
                {
                    result.Add(new TrendingEntryDto(id, Math.Round(entry.Score, 2), rank++));
                }
            }

            return result;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                ex,
                "Lectura ZREVRANGE de trending en Redis falló para scope '{Scope}'. Degradando fail-open a memoria local.",
                scope);
            return await _localFallback.GetTopAsync(scope, clamped, cancellationToken);
        }
    }

    internal static string BuildZSetKey(string normalizedPrefix, string scope) =>
        $"{normalizedPrefix}trending:{scope.ToLowerInvariant()}";
}
