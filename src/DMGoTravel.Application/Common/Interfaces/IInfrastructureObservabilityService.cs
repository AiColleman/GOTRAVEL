namespace DMGoTravel.Application.Common.Interfaces;

public sealed record DependencyLatencyStatusDto(
    string Name,
    string Provider,
    string Status,
    double LatencyMs,
    string? Detail = null);

public sealed record InfrastructureDependenciesOverviewDto(
    DependencyLatencyStatusDto Postgres,
    DependencyLatencyStatusDto Cache,
    DependencyLatencyStatusDto Messaging);

public sealed record CacheObservabilityMetricsDto(
    string Provider,
    bool Enabled,
    int TtlSeconds,
    string InstancePrefix,
    long Hits,
    long Misses,
    double HitRatioPercent,
    long Writes,
    long Fallbacks,
    long Invalidations,
    IReadOnlyDictionary<string, long> Epochs);

public sealed record QueuePipelineStatsDto(
    string Key,
    string DisplayName,
    string RoutingKey,
    string PrimaryQueue,
    uint ReadyCount,
    uint ConsumerCount,
    string RetryQueue,
    uint RetryCount,
    string DlqQueue,
    uint DlqCount,
    string? DelayedQueue,
    uint DelayedCount,
    bool BrokerConnected);

public sealed record InfrastructureOverviewDto(
    string OverallStatus,
    DateTime ObservedAtUtc,
    InfrastructureDependenciesOverviewDto Dependencies,
    CacheObservabilityMetricsDto Cache,
    IReadOnlyList<QueuePipelineStatsDto> Queues);

public sealed record CachePurgeResultDto(
    string Scope,
    IReadOnlyList<string> PurgedScopes,
    IReadOnlyDictionary<string, long> Epochs,
    DateTime PurgedAtUtc);

public sealed record DlqReplayResultDto(
    string QueueKey,
    string DlqQueue,
    string TargetRoutingKey,
    int RequestedMaxMessages,
    int ReplayedCount,
    uint RemainingDlqCount,
    DateTime ReplayedAtUtc);

public interface IInfrastructureObservabilityService
{
    Task<InfrastructureOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);

    Task<CachePurgeResultDto> PurgeCacheAsync(
        string? scope,
        CancellationToken cancellationToken = default);

    Task<DlqReplayResultDto> ReplayDeadLetterQueueAsync(
        string queueKey,
        int maxMessages = 25,
        CancellationToken cancellationToken = default);
}
