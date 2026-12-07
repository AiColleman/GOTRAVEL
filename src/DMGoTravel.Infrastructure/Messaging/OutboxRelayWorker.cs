using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Domain.Modules.Audit;
using DMGoTravel.Domain.Modules.Notifications;
using DMGoTravel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Infrastructure.Messaging;

/// <summary>
/// Publica de manera confiable registros pendientes del Outbox transaccional de PostgreSQL hacia RabbitMQ,
/// reclamando filas atómicamente vía SQL sin colisionar con RowVersion ni duplicar entre réplicas (ADR-018 / FR-006 / FR-012).
/// </summary>
public sealed class OutboxRelayWorker : BackgroundService
{
    private const int BatchSize = 50;
    private static readonly TimeSpan StaleQueuedReconciliationWindow = TimeSpan.FromSeconds(60);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqConnectionProvider _connectionProvider;
    private readonly RabbitMqMessagePublisher _publisher;
    private readonly OutboxWakeupSignal _wakeupSignal;
    private readonly IOptions<MessagingOptions> _options;
    private readonly ILogger<OutboxRelayWorker> _logger;

    public OutboxRelayWorker(
        IServiceScopeFactory scopeFactory,
        RabbitMqConnectionProvider connectionProvider,
        RabbitMqMessagePublisher publisher,
        OutboxWakeupSignal wakeupSignal,
        IOptions<MessagingOptions> options,
        ILogger<OutboxRelayWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _connectionProvider = connectionProvider;
        _publisher = publisher;
        _wakeupSignal = wakeupSignal;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = _options.Value;
        if (!opts.IsRabbitMqEnabled)
        {
            return;
        }

        var pollDelay = TimeSpan.FromMilliseconds(Math.Clamp(opts.OutboxRelayPollSeconds * 1000, 250, 30_000));

        // Breve espera inicial para permitir que las migraciones de arranque finalicen en Development
        await Task.Delay(TimeSpan.FromMilliseconds(250), stoppingToken);

        // Asegurar declaración temprana de exchanges y colas en RabbitMQ incluso si aún no hay eventos pendientes
        await _connectionProvider.TryGetOpenConnectionAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RelayBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Ciclo de OutboxRelayWorker encontró un error temporal; los eventos siguen seguros en PostgreSQL.");
            }

            await _wakeupSignal.WaitAsync(pollDelay, stoppingToken);
        }
    }

    public async Task<int> RelayBatchAsync(CancellationToken cancellationToken = default)
    {
        var connection = await _connectionProvider.TryGetOpenConnectionAsync(cancellationToken);
        if (connection is null)
        {
            return 0;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();
        var now = clock.UtcNow;
        var staleCutoff = now - StaleQueuedReconciliationWindow;

        var relayedCount = 0;

        var dueDeliveries = await db.NotificationDeliveries
            .AsNoTracking()
            .Where(d =>
                d.Status == NotificationDelivery.StatusPending &&
                (d.NextRetryAtUtc == null || d.NextRetryAtUtc <= now) &&
                (EF.Property<DateTime?>(d, "QueuedAtUtc") == null || EF.Property<DateTime?>(d, "QueuedAtUtc") <= staleCutoff))
            .OrderBy(d => d.CreatedAtUtc)
            .Select(d => new { d.Id, d.PublicId, d.CorrelationId })
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var candidate in dueDeliveries)
        {
            var claimed = await db.NotificationDeliveries
                .Where(d =>
                    d.Id == candidate.Id &&
                    d.Status == NotificationDelivery.StatusPending &&
                    (EF.Property<DateTime?>(d, "QueuedAtUtc") == null || EF.Property<DateTime?>(d, "QueuedAtUtc") <= staleCutoff))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(d => EF.Property<DateTime?>(d, "QueuedAtUtc"), now),
                    cancellationToken);

            if (claimed == 0)
            {
                continue;
            }

            try
            {
                await _publisher.PublishAsync(
                    routingKey: RabbitMqTopology.NotificationRoutingKey,
                    eventType: RabbitMqTopology.NotificationEventType,
                    payload: new NotificationDispatchPayload(candidate.PublicId),
                    correlationId: candidate.CorrelationId,
                    cancellationToken: cancellationToken);

                relayedCount++;
            }
            catch
            {
                await db.NotificationDeliveries
                    .Where(d => d.Id == candidate.Id)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(d => EF.Property<DateTime?>(d, "QueuedAtUtc"), (DateTime?)null),
                        cancellationToken);
                throw;
            }
        }

        var dueAudits = await db.PendingAuditEntries
            .AsNoTracking()
            .Where(p =>
                p.Status == PendingAuditEntry.StatusPending &&
                p.NextRetryAtUtc <= now &&
                (EF.Property<DateTime?>(p, "QueuedAtUtc") == null || EF.Property<DateTime?>(p, "QueuedAtUtc") <= staleCutoff))
            .OrderBy(p => p.NextRetryAtUtc)
            .ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.CorrelationId })
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var candidate in dueAudits)
        {
            var claimed = await db.PendingAuditEntries
                .Where(p =>
                    p.Id == candidate.Id &&
                    p.Status == PendingAuditEntry.StatusPending &&
                    (EF.Property<DateTime?>(p, "QueuedAtUtc") == null || EF.Property<DateTime?>(p, "QueuedAtUtc") <= staleCutoff))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(p => EF.Property<DateTime?>(p, "QueuedAtUtc"), now),
                    cancellationToken);

            if (claimed == 0)
            {
                continue;
            }

            try
            {
                await _publisher.PublishAsync(
                    routingKey: RabbitMqTopology.AuditRecoveryRoutingKey,
                    eventType: RabbitMqTopology.AuditRecoveryEventType,
                    payload: new PendingAuditRecoveryPayload(candidate.Id),
                    correlationId: candidate.CorrelationId,
                    cancellationToken: cancellationToken);

                relayedCount++;
            }
            catch
            {
                await db.PendingAuditEntries
                    .Where(p => p.Id == candidate.Id)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(p => EF.Property<DateTime?>(p, "QueuedAtUtc"), (DateTime?)null),
                        cancellationToken);
                throw;
            }
        }

        if (relayedCount > 0)
        {
            _logger.LogInformation("OutboxRelayWorker publicó {Count} eventos pendientes hacia RabbitMQ.", relayedCount);
        }

        return relayedCount;
    }
}
