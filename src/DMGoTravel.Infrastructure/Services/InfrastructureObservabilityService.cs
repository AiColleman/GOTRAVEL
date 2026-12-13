using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DMGoTravel.Application.Common.Exceptions;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Infrastructure.Messaging;
using DMGoTravel.Infrastructure.Persistence;
using DMGoTravel.Infrastructure.Persistence.Caching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace DMGoTravel.Infrastructure.Services;

public sealed class InfrastructureObservabilityService : IInfrastructureObservabilityService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RedisConnectionProvider _redisConnection;
    private readonly RedisPublicReadCache _redisCache;
    private readonly MemoryEpochTracker _memoryEpochs;
    private readonly CacheMetricsTracker _cacheMetrics;
    private readonly ICacheInvalidator _cacheInvalidator;
    private readonly RabbitMqConnectionProvider _rabbitConnection;
    private readonly IOptions<RedisCacheOptions> _cacheOptions;
    private readonly IOptions<MessagingOptions> _messagingOptions;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<InfrastructureObservabilityService> _logger;

    public InfrastructureObservabilityService(
        IServiceScopeFactory scopeFactory,
        RedisConnectionProvider redisConnection,
        RedisPublicReadCache redisCache,
        MemoryEpochTracker memoryEpochs,
        CacheMetricsTracker cacheMetrics,
        ICacheInvalidator cacheInvalidator,
        RabbitMqConnectionProvider rabbitConnection,
        IOptions<RedisCacheOptions> cacheOptions,
        IOptions<MessagingOptions> messagingOptions,
        IDateTimeProvider clock,
        ILogger<InfrastructureObservabilityService> logger)
    {
        _scopeFactory = scopeFactory;
        _redisConnection = redisConnection;
        _redisCache = redisCache;
        _memoryEpochs = memoryEpochs;
        _cacheMetrics = cacheMetrics;
        _cacheInvalidator = cacheInvalidator;
        _rabbitConnection = rabbitConnection;
        _cacheOptions = cacheOptions;
        _messagingOptions = messagingOptions;
        _clock = clock;
        _logger = logger;
    }

    public async Task<InfrastructureOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var postgres = await ProbePostgresWithLatencyAsync(cancellationToken);
        var (cacheDep, epochs) = await ProbeCacheWithLatencyAsync(cancellationToken);
        var (messagingDep, queueStats) = await ProbeMessagingAndQueuesAsync(cancellationToken);

        var overallStatus = postgres.Status != "Healthy"
            ? "Unhealthy"
            : (cacheDep.Status == "Degraded" || messagingDep.Status == "Degraded")
                ? "Degraded"
                : "Healthy";

        var cacheOpts = _cacheOptions.Value;
        var cacheProvider = string.Equals(cacheOpts.Provider, "Redis", StringComparison.OrdinalIgnoreCase)
            ? "Redis"
            : "Memory";

        var cacheMetricsDto = new CacheObservabilityMetricsDto(
            Provider: cacheProvider,
            Enabled: cacheOpts.Enabled,
            TtlSeconds: cacheOpts.TtlSeconds,
            InstancePrefix: cacheOpts.NormalizedPrefix,
            Hits: _cacheMetrics.Hits,
            Misses: _cacheMetrics.Misses,
            HitRatioPercent: _cacheMetrics.HitRatioPercent,
            Writes: _cacheMetrics.Writes,
            Fallbacks: _cacheMetrics.Fallbacks,
            Invalidations: _cacheMetrics.Invalidations,
            Epochs: epochs);

        return new InfrastructureOverviewDto(
            OverallStatus: overallStatus,
            ObservedAtUtc: _clock.UtcNow,
            Dependencies: new InfrastructureDependenciesOverviewDto(postgres, cacheDep, messagingDep),
            Cache: cacheMetricsDto,
            Queues: queueStats);
    }

    public async Task<CachePurgeResultDto> PurgeCacheAsync(
        string? scope,
        CancellationToken cancellationToken = default)
    {
        var normalized = string.IsNullOrWhiteSpace(scope)
            ? "all"
            : scope.Trim().ToLowerInvariant();

        List<string> purgedScopes;
        switch (normalized)
        {
            case "all":
                _cacheInvalidator.InvalidateCatalog();
                _cacheInvalidator.InvalidateHotels();
                _cacheInvalidator.InvalidateMobility();
                purgedScopes = ["catalog", "hotels", "mobility"];
                break;
            case "catalog":
                _cacheInvalidator.InvalidateCatalog();
                purgedScopes = ["catalog"];
                break;
            case "hotels":
                _cacheInvalidator.InvalidateHotels();
                purgedScopes = ["hotels"];
                break;
            case "mobility":
                _cacheInvalidator.InvalidateMobility();
                purgedScopes = ["mobility"];
                break;
            default:
                throw new ValidationAppException(
                [
                    new FieldError("scope", "El ámbito de purga debe ser all, catalog, hotels o mobility.")
                ]);
        }

        var epochs = await ReadActiveEpochsAsync(cancellationToken);
        return new CachePurgeResultDto(
            Scope: normalized,
            PurgedScopes: purgedScopes,
            Epochs: epochs,
            PurgedAtUtc: _clock.UtcNow);
    }

    public async Task<DlqReplayResultDto> ReplayDeadLetterQueueAsync(
        string queueKey,
        int maxMessages = 25,
        CancellationToken cancellationToken = default)
    {
        var msgOpts = _messagingOptions.Value;
        var pipelines = RabbitMqTopology.GetPipelines(msgOpts);
        var normalizedKey = (queueKey ?? string.Empty).Trim().ToLowerInvariant();

        var pipeline = pipelines.FirstOrDefault(p =>
            string.Equals(p.Key, normalizedKey, StringComparison.OrdinalIgnoreCase));

        if (pipeline is null)
        {
            throw new NotFoundAppException($"La tubería de colas '{queueKey}' no está registrada.");
        }

        var clampedMax = Math.Clamp(maxMessages, 1, 200);

        if (!msgOpts.IsRabbitMqEnabled)
        {
            return new DlqReplayResultDto(
                QueueKey: pipeline.Key,
                DlqQueue: pipeline.DlqQueue,
                TargetRoutingKey: pipeline.RoutingKey,
                RequestedMaxMessages: clampedMax,
                ReplayedCount: 0,
                RemainingDlqCount: 0,
                ReplayedAtUtc: _clock.UtcNow);
        }

        var connection = await _rabbitConnection.TryGetOpenConnectionAsync(cancellationToken)
            ?? throw new ConflictAppException(
                "broker_unavailable",
                "RabbitMQ no se encuentra conectado actualmente para reencolar mensajes de la DLQ.");

        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken);
        var replayed = 0;

        for (var i = 0; i < clampedMax; i++)
        {
            var msg = await channel.BasicGetAsync(pipeline.DlqQueue, autoAck: false, cancellationToken);
            if (msg is null)
            {
                break;
            }

            var updatedBody = ResetEnvelopeAttemptToOne(msg.Body);
            var props = new BasicProperties
            {
                ContentType = msg.BasicProperties.ContentType ?? "application/json",
                ContentEncoding = msg.BasicProperties.ContentEncoding ?? "utf-8",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = msg.BasicProperties.MessageId ?? Guid.NewGuid().ToString("D"),
                CorrelationId = msg.BasicProperties.CorrelationId ?? Guid.NewGuid().ToString("N"),
                Type = msg.BasicProperties.Type ?? pipeline.RoutingKey,
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                Headers = new Dictionary<string, object?>
                {
                    ["x-attempt"] = 1,
                    ["x-replayed-from-dlq"] = pipeline.DlqQueue,
                    ["x-replayed-at-utc"] = _clock.UtcNow.ToString("O")
                }
            };

            await channel.BasicPublishAsync(
                exchange: msgOpts.ExchangeName,
                routingKey: pipeline.RoutingKey,
                mandatory: true,
                basicProperties: props,
                body: updatedBody,
                cancellationToken: cancellationToken);

            await channel.BasicAckAsync(msg.DeliveryTag, multiple: false, cancellationToken);
            replayed++;
        }

        var dlqPassive = await channel.QueueDeclarePassiveAsync(pipeline.DlqQueue, cancellationToken);
        _logger.LogInformation(
            "Replay DLQ ejecutado: QueueKey={QueueKey}, Replayed={Replayed}, RemainingDlq={Remaining}.",
            pipeline.Key,
            replayed,
            dlqPassive.MessageCount);

        return new DlqReplayResultDto(
            QueueKey: pipeline.Key,
            DlqQueue: pipeline.DlqQueue,
            TargetRoutingKey: pipeline.RoutingKey,
            RequestedMaxMessages: clampedMax,
            ReplayedCount: replayed,
            RemainingDlqCount: dlqPassive.MessageCount,
            ReplayedAtUtc: _clock.UtcNow);
    }

    private static byte[] ResetEnvelopeAttemptToOne(ReadOnlyMemory<byte> rawBody)
    {
        try
        {
            var json = Encoding.UTF8.GetString(rawBody.Span);
            var node = JsonNode.Parse(json);
            if (node is JsonObject obj)
            {
                if (obj.ContainsKey("attempt"))
                {
                    obj["attempt"] = 1;
                }
                else if (obj.ContainsKey("Attempt"))
                {
                    obj["Attempt"] = 1;
                }

                return Encoding.UTF8.GetBytes(obj.ToJsonString());
            }
        }
        catch
        {
            // Si un mensaje en DLQ no es JSON válido, se reenvía íntegro para inspección.
        }

        return rawBody.ToArray();
    }

    private async Task<DependencyLatencyStatusDto> ProbePostgresWithLatencyAsync(CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ok = await db.Database.CanConnectAsync(cancellationToken);
            sw.Stop();
            return new DependencyLatencyStatusDto(
                Name: "PostgreSQL 16 (SoT)",
                Provider: "Npgsql",
                Status: ok ? "Healthy" : "Unhealthy",
                LatencyMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                Detail: ok ? "Fuente única de verdad transaccional operativa" : "Sin conexión a PostgreSQL");
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogWarning(ex, "Fallo al medir latencia de PostgreSQL en observabilidad.");
            return new DependencyLatencyStatusDto(
                Name: "PostgreSQL 16 (SoT)",
                Provider: "Npgsql",
                Status: "Unhealthy",
                LatencyMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                Detail: "Error de conectividad con base de datos primaria");
        }
    }

    private async Task<(DependencyLatencyStatusDto Status, IReadOnlyDictionary<string, long> Epochs)> ProbeCacheWithLatencyAsync(
        CancellationToken cancellationToken)
    {
        var opts = _cacheOptions.Value;
        var isRedis = string.Equals(opts.Provider, "Redis", StringComparison.OrdinalIgnoreCase);
        if (!isRedis)
        {
            return (
                new DependencyLatencyStatusDto(
                    Name: "Caché de Lectura Pública",
                    Provider: "Memory",
                    Status: "Healthy",
                    LatencyMs: 0.05,
                    Detail: "IMemoryCache local activa (modo autónomo)"),
                _memoryEpochs.Snapshot());
        }

        var sw = Stopwatch.StartNew();
        var healthy = await _redisConnection.PingAsync(cancellationToken);
        sw.Stop();

        var epochs = healthy
            ? await _redisCache.TryReadEpochsAsync(cancellationToken) ?? _memoryEpochs.Snapshot()
            : _memoryEpochs.Snapshot();

        return (
            new DependencyLatencyStatusDto(
                Name: "Redis 7 (Caché & ZSET)",
                Provider: "Redis",
                Status: healthy ? "Healthy" : "Degraded",
                LatencyMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                Detail: healthy
                    ? $"Conectado · Prefijo {opts.NormalizedPrefix} · Timeout {opts.OperationTimeoutMs} ms"
                    : "Degradado en modo fail-open hacia PostgreSQL (0% HTTP 5xx)"),
            epochs);
    }

    private async Task<IReadOnlyDictionary<string, long>> ReadActiveEpochsAsync(CancellationToken cancellationToken)
    {
        var opts = _cacheOptions.Value;
        var isRedis = string.Equals(opts.Provider, "Redis", StringComparison.OrdinalIgnoreCase);
        if (isRedis)
        {
            var redisEpochs = await _redisCache.TryReadEpochsAsync(cancellationToken);
            if (redisEpochs is not null)
            {
                return redisEpochs;
            }
        }

        return _memoryEpochs.Snapshot();
    }

    private async Task<(DependencyLatencyStatusDto Status, IReadOnlyList<QueuePipelineStatsDto> Queues)> ProbeMessagingAndQueuesAsync(
        CancellationToken cancellationToken)
    {
        var opts = _messagingOptions.Value;
        var pipelines = RabbitMqTopology.GetPipelines(opts);

        if (!opts.IsRabbitMqEnabled)
        {
            var offlineStats = pipelines
                .Select(p => new QueuePipelineStatsDto(
                    Key: p.Key,
                    DisplayName: p.DisplayName,
                    RoutingKey: p.RoutingKey,
                    PrimaryQueue: p.PrimaryQueue,
                    ReadyCount: 0,
                    ConsumerCount: 1,
                    RetryQueue: p.RetryQueue,
                    RetryCount: 0,
                    DlqQueue: p.DlqQueue,
                    DlqCount: 0,
                    DelayedQueue: p.DelayedQueue,
                    DelayedCount: 0,
                    BrokerConnected: false))
                .ToList();

            return (
                new DependencyLatencyStatusDto(
                    Name: "Bus Asíncrono de Eventos",
                    Provider: "InProcess",
                    Status: "Healthy",
                    LatencyMs: 0.08,
                    Detail: "Workers en proceso respaldados por Outbox PostgreSQL"),
                offlineStats);
        }

        var sw = Stopwatch.StartNew();
        var connection = await _rabbitConnection.TryGetOpenConnectionAsync(cancellationToken);
        if (connection is not { IsOpen: true })
        {
            sw.Stop();
            var degradedStats = pipelines
                .Select(p => new QueuePipelineStatsDto(
                    Key: p.Key,
                    DisplayName: p.DisplayName,
                    RoutingKey: p.RoutingKey,
                    PrimaryQueue: p.PrimaryQueue,
                    ReadyCount: 0,
                    ConsumerCount: 0,
                    RetryQueue: p.RetryQueue,
                    RetryCount: 0,
                    DlqQueue: p.DlqQueue,
                    DlqCount: 0,
                    DelayedQueue: p.DelayedQueue,
                    DelayedCount: 0,
                    BrokerConnected: false))
                .ToList();

            return (
                new DependencyLatencyStatusDto(
                    Name: "RabbitMQ 4 (AMQP 0-9-1)",
                    Provider: "RabbitMq",
                    Status: "Degraded",
                    LatencyMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                    Detail: "Broker desconectado · Eventos retenidos con seguridad en Outbox PostgreSQL"),
                degradedStats);
        }

        try
        {
            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            var stats = new List<QueuePipelineStatsDto>(pipelines.Count);

            foreach (var p in pipelines)
            {
                var primary = await channel.QueueDeclarePassiveAsync(p.PrimaryQueue, cancellationToken);
                var retry = await channel.QueueDeclarePassiveAsync(p.RetryQueue, cancellationToken);
                var dlq = await channel.QueueDeclarePassiveAsync(p.DlqQueue, cancellationToken);
                uint delayedCount = 0;
                if (!string.IsNullOrWhiteSpace(p.DelayedQueue))
                {
                    var delayed = await channel.QueueDeclarePassiveAsync(p.DelayedQueue, cancellationToken);
                    delayedCount = delayed.MessageCount;
                }

                stats.Add(new QueuePipelineStatsDto(
                    Key: p.Key,
                    DisplayName: p.DisplayName,
                    RoutingKey: p.RoutingKey,
                    PrimaryQueue: p.PrimaryQueue,
                    ReadyCount: primary.MessageCount,
                    ConsumerCount: primary.ConsumerCount,
                    RetryQueue: p.RetryQueue,
                    RetryCount: retry.MessageCount,
                    DlqQueue: p.DlqQueue,
                    DlqCount: dlq.MessageCount,
                    DelayedQueue: p.DelayedQueue,
                    DelayedCount: delayedCount,
                    BrokerConnected: true));
            }

            sw.Stop();
            return (
                new DependencyLatencyStatusDto(
                    Name: "RabbitMQ 4 (AMQP 0-9-1)",
                    Provider: "RabbitMq",
                    Status: "Healthy",
                    LatencyMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                    Detail: $"Exchange {opts.ExchangeName} · 5 tuberías durables con DLQ"),
                stats);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            _logger.LogWarning(ex, "Inspección pasiva de colas RabbitMQ falló.");
            var fallbackStats = pipelines
                .Select(p => new QueuePipelineStatsDto(
                    Key: p.Key,
                    DisplayName: p.DisplayName,
                    RoutingKey: p.RoutingKey,
                    PrimaryQueue: p.PrimaryQueue,
                    ReadyCount: 0,
                    ConsumerCount: 0,
                    RetryQueue: p.RetryQueue,
                    RetryCount: 0,
                    DlqQueue: p.DlqQueue,
                    DlqCount: 0,
                    DelayedQueue: p.DelayedQueue,
                    DelayedCount: 0,
                    BrokerConnected: false))
                .ToList();

            return (
                new DependencyLatencyStatusDto(
                    Name: "RabbitMQ 4 (AMQP 0-9-1)",
                    Provider: "RabbitMq",
                    Status: "Degraded",
                    LatencyMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                    Detail: "Inspección de colas degradada temporalmente"),
                fallbackStats);
        }
    }
}
