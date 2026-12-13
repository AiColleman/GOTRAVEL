using DMGoTravel.Application.Common.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace DMGoTravel.Infrastructure.Persistence.Caching;

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public bool Enabled { get; set; } = true;
    public int WindowSeconds { get; set; } = 60;
    public int LoginPermitLimit { get; set; } = 15;
    public int RegisterPermitLimit { get; set; } = 10;
    public int ForgotPasswordPermitLimit { get; set; } = 8;
    public int CreateReservationPermitLimit { get; set; } = 12;

    public int ResolveLimit(string policy) => policy switch
    {
        "auth.login" => LoginPermitLimit,
        "auth.register" => RegisterPermitLimit,
        "auth.forgot_password" => ForgotPasswordPermitLimit,
        "reservations.create" => CreateReservationPermitLimit,
        _ => 30
    };
}

/// <summary>
/// Limitador de tasa distribuido sobre Redis con fallback local en IMemoryCache y degradación fail-open (RP06).
/// </summary>
public sealed class DistributedRateLimiter : IDistributedRateLimiter
{
    private readonly RedisConnectionProvider _redisConnection;
    private readonly IMemoryCache _memoryCache;
    private readonly IOptions<RedisCacheOptions> _redisOptions;
    private readonly IOptions<RateLimitingOptions> _rateOptions;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<DistributedRateLimiter> _logger;
    private readonly object _localLock = new();

    public DistributedRateLimiter(
        RedisConnectionProvider redisConnection,
        IMemoryCache memoryCache,
        IOptions<RedisCacheOptions> redisOptions,
        IOptions<RateLimitingOptions> rateOptions,
        IDateTimeProvider clock,
        ILogger<DistributedRateLimiter> logger)
    {
        _redisConnection = redisConnection;
        _memoryCache = memoryCache;
        _redisOptions = redisOptions;
        _rateOptions = rateOptions;
        _clock = clock;
        _logger = logger;
    }

    public async Task<RateLimitDecision> EvaluateAsync(
        string policy,
        string subjectKey,
        CancellationToken cancellationToken = default)
    {
        var opts = _rateOptions.Value;
        var limit = Math.Max(1, opts.ResolveLimit(policy));
        if (!opts.Enabled)
        {
            return new RateLimitDecision(true, policy, limit, limit, 0);
        }

        var windowSeconds = Math.Max(1, opts.WindowSeconds);
        var nowUnix = new DateTimeOffset(_clock.UtcNow, TimeSpan.Zero).ToUnixTimeSeconds();
        var windowBucket = nowUnix / windowSeconds;
        var retryAfterSeconds = Math.Max(1, (int)(((windowBucket + 1) * windowSeconds) - nowUnix));
        var normalizedSubject = string.IsNullOrWhiteSpace(subjectKey) ? "anon" : subjectKey.Trim();

        var redisOpts = _redisOptions.Value;
        var bucketKey = $"{redisOpts.NormalizedPrefix}ratelimit:{policy}:{normalizedSubject}:{windowBucket}";

        if (string.Equals(redisOpts.Provider, "Redis", StringComparison.OrdinalIgnoreCase))
        {
            var db = _redisConnection.TryGetDatabase();
            if (db is not null)
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    cts.CancelAfter(Math.Clamp(redisOpts.OperationTimeoutMs, 50, 5000));

                    var count = await db.StringIncrementAsync(bucketKey).WaitAsync(cts.Token);
                    if (count == 1)
                    {
                        await db.KeyExpireAsync(
                            bucketKey,
                            TimeSpan.FromSeconds(windowSeconds + 5),
                            ExpireWhen.HasNoExpiry).WaitAsync(cts.Token);
                    }

                    var allowed = count <= limit;
                    var remaining = (int)Math.Max(0, limit - count);
                    return new RateLimitDecision(allowed, policy, limit, remaining, allowed ? 0 : retryAfterSeconds);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning(
                        ex,
                        "Evaluación de rate limiting en Redis falló para '{Policy}'. Degradando fail-open a ventana local.",
                        policy);
                }
            }
        }

        return EvaluateInMemory(bucketKey, policy, limit, windowSeconds, retryAfterSeconds);
    }

    private RateLimitDecision EvaluateInMemory(
        string bucketKey,
        string policy,
        int limit,
        int windowSeconds,
        int retryAfterSeconds)
    {
        try
        {
            long current;
            lock (_localLock)
            {
                var existing = _memoryCache.TryGetValue<long>(bucketKey, out var val) ? val : 0L;
                current = existing + 1;
                _memoryCache.Set(bucketKey, current, TimeSpan.FromSeconds(windowSeconds + 2));
            }

            var allowed = current <= limit;
            var remaining = (int)Math.Max(0, limit - current);
            return new RateLimitDecision(allowed, policy, limit, remaining, allowed ? 0 : retryAfterSeconds);
        }
        catch
        {
            // Fail-open absoluto (RP06)
            return new RateLimitDecision(true, policy, limit, limit, 0);
        }
    }
}
