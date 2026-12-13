namespace DMGoTravel.Infrastructure.Persistence.Caching;

/// <summary>
/// Contadores atómicos en proceso para telemetría administrativa del subsistema de caché (Spec 016).
/// </summary>
public sealed class CacheMetricsTracker
{
    private long _hits;
    private long _misses;
    private long _writes;
    private long _fallbacks;
    private long _invalidations;

    public long Hits => Interlocked.Read(ref _hits);
    public long Misses => Interlocked.Read(ref _misses);
    public long Writes => Interlocked.Read(ref _writes);
    public long Fallbacks => Interlocked.Read(ref _fallbacks);
    public long Invalidations => Interlocked.Read(ref _invalidations);

    public double HitRatioPercent
    {
        get
        {
            var hits = Hits;
            var total = hits + Misses;
            return total <= 0 ? 0.0 : Math.Round((double)hits * 100.0 / total, 2);
        }
    }

    public void RecordHit() => Interlocked.Increment(ref _hits);
    public void RecordMiss() => Interlocked.Increment(ref _misses);
    public void RecordWrite() => Interlocked.Increment(ref _writes);
    public void RecordFallback() => Interlocked.Increment(ref _fallbacks);
    public void RecordInvalidation() => Interlocked.Increment(ref _invalidations);
}
