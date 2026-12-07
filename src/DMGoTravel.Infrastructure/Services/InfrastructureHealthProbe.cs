using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Infrastructure.Messaging;
using DMGoTravel.Infrastructure.Persistence;
using DMGoTravel.Infrastructure.Persistence.Caching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Infrastructure.Services;

public sealed class InfrastructureHealthProbe : IInfrastructureHealthProbe
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RedisConnectionProvider _redis;
    private readonly RabbitMqConnectionProvider _rabbitMq;
    private readonly IOptions<RedisCacheOptions> _cacheOptions;
    private readonly IOptions<MessagingOptions> _messagingOptions;
    private readonly ILogger<InfrastructureHealthProbe> _logger;

    public InfrastructureHealthProbe(
        IServiceScopeFactory scopeFactory,
        RedisConnectionProvider redis,
        RabbitMqConnectionProvider rabbitMq,
        IOptions<RedisCacheOptions> cacheOptions,
        IOptions<MessagingOptions> messagingOptions,
        ILogger<InfrastructureHealthProbe> logger)
    {
        _scopeFactory = scopeFactory;
        _redis = redis;
        _rabbitMq = rabbitMq;
        _cacheOptions = cacheOptions;
        _messagingOptions = messagingOptions;
        _logger = logger;
    }

    public async Task<InfrastructureHealthSnapshot> ProbeAsync(CancellationToken cancellationToken = default)
    {
        var postgresHealthy = await CheckPostgresAsync(cancellationToken);

        var cacheOpts = _cacheOptions.Value;
        var cacheProvider = string.Equals(cacheOpts.Provider, "Redis", StringComparison.OrdinalIgnoreCase)
            ? "Redis"
            : "Memory";
        var cacheStatus = "Healthy";
        if (cacheProvider == "Redis")
        {
            var redisOk = await _redis.PingAsync(cancellationToken);
            cacheStatus = redisOk ? "Healthy" : "Degraded";
        }

        var msgOpts = _messagingOptions.Value;
        var messagingProvider = msgOpts.IsRabbitMqEnabled ? "RabbitMq" : "InProcess";
        var messagingStatus = "Healthy";
        if (msgOpts.IsRabbitMqEnabled)
        {
            var rabbitOk = await _rabbitMq.CheckHealthAsync(cancellationToken);
            messagingStatus = rabbitOk ? "Healthy" : "Degraded";
        }

        var overallStatus = !postgresHealthy
            ? "Unhealthy"
            : (cacheStatus == "Degraded" || messagingStatus == "Degraded")
                ? "Degraded"
                : "Healthy";

        return new InfrastructureHealthSnapshot(
            OverallStatus: overallStatus,
            IsPostgresHealthy: postgresHealthy,
            Dependencies: new InfrastructureDependenciesHealth(
                Postgres: new DependencyHealthStatus(postgresHealthy ? "Healthy" : "Unhealthy"),
                Cache: new ProviderHealthStatus(cacheProvider, cacheStatus),
                Messaging: new ProviderHealthStatus(messagingProvider, messagingStatus)));
    }

    private async Task<bool> CheckPostgresAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await db.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sondeo de salud PostgreSQL falló.");
            return false;
        }
    }
}
