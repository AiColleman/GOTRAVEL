using System.Text;
using System.Text.Json;
using DMGoTravel.Application.Features.Audit.RecoverPendingAudit;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace DMGoTravel.Infrastructure.Messaging;

public sealed class RabbitMqPendingAuditConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqConnectionProvider _connectionProvider;
    private readonly RabbitMqMessagePublisher _publisher;
    private readonly IOptions<MessagingOptions> _options;
    private readonly ILogger<RabbitMqPendingAuditConsumer> _logger;

    public RabbitMqPendingAuditConsumer(
        IServiceScopeFactory scopeFactory,
        RabbitMqConnectionProvider connectionProvider,
        RabbitMqMessagePublisher publisher,
        IOptions<MessagingOptions> options,
        ILogger<RabbitMqPendingAuditConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _connectionProvider = connectionProvider;
        _publisher = publisher;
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

        var queueName = RabbitMqTopology.AuditRecoveryQueue(opts);

        while (!stoppingToken.IsCancellationRequested)
        {
            IChannel? channel = null;
            try
            {
                var connection = await _connectionProvider.TryGetOpenConnectionAsync(stoppingToken);
                if (connection is null)
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                    continue;
                }

                channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await channel.BasicQosAsync(0, Math.Max((ushort)1, opts.PrefetchCount), global: false, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    await HandleDeliveryAsync(channel, queueName, opts, ea, stoppingToken);
                };

                await channel.BasicConsumeAsync(
                    queue: queueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                while (!stoppingToken.IsCancellationRequested && channel.IsOpen)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Consumidor RabbitMQ de recuperación de auditoría perdió el canal; reconectando.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
            finally
            {
                if (channel is not null)
                {
                    try { await channel.CloseAsync(); } catch { /* ignore */ }
                    channel.Dispose();
                }
            }
        }
    }

    private async Task HandleDeliveryAsync(
        IChannel channel,
        string queueName,
        MessagingOptions opts,
        BasicDeliverEventArgs ea,
        CancellationToken cancellationToken)
    {
        MessageEnvelope<PendingAuditRecoveryPayload>? envelope;
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            envelope = JsonSerializer.Deserialize<MessageEnvelope<PendingAuditRecoveryPayload>>(
                json,
                RabbitMqMessagePublisher.JsonOptions);

            if (envelope?.Payload is null || envelope.Payload.PendingAuditId <= 0)
            {
                _logger.LogWarning("Mensaje malformado en {Queue}; enviando a DLQ.", queueName);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
                return;
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "JSON inválido en {Queue}; rechazando hacia DLQ.", queueName);
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
            return;
        }

        try
        {
            var attempt = Math.Max(1, envelope.Attempt);
            var maxAttempts = Math.Max(1, opts.MaxRetries);

            using var scope = _scopeFactory.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var outcome = await mediator.Send(
                new RecoverPendingAuditByIdCommand(envelope.Payload.PendingAuditId, attempt, maxAttempts),
                cancellationToken);

            switch (outcome)
            {
                case SingleAuditRecoveryOutcome.Recovered:
                case SingleAuditRecoveryOutcome.AlreadyProcessed:
                    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken);
                    break;

                case SingleAuditRecoveryOutcome.TransientFailureRetry when attempt < maxAttempts:
                    await TryPublishToRetryOrRequeueAsync(
                        channel,
                        queueName,
                        opts,
                        envelope with { Attempt = attempt + 1 },
                        ea.DeliveryTag,
                        cancellationToken);
                    break;

                default:
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
                    break;
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            var attempt = Math.Max(1, envelope.Attempt);
            if (attempt < Math.Max(1, opts.MaxRetries))
            {
                _logger.LogWarning(ex, "Error temporal procesando recuperación de auditoría {Id}; enviando a retry.", envelope.Payload.PendingAuditId);
                await TryPublishToRetryOrRequeueAsync(
                    channel,
                    queueName,
                    opts,
                    envelope with { Attempt = attempt + 1 },
                    ea.DeliveryTag,
                    cancellationToken);
            }
            else
            {
                _logger.LogError(ex, "Error persistente procesando recuperación de auditoría {Id}; enviando a DLQ.", envelope.Payload.PendingAuditId);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
            }
        }
    }

    private async Task TryPublishToRetryOrRequeueAsync(
        IChannel channel,
        string queueName,
        MessagingOptions opts,
        MessageEnvelope<PendingAuditRecoveryPayload> retryEnvelope,
        ulong deliveryTag,
        CancellationToken cancellationToken)
    {
        try
        {
            await _publisher.PublishEnvelopeAsync(
                exchange: opts.RetryExchangeName,
                routingKey: RabbitMqTopology.RetryRoutingKeyFor(queueName),
                envelope: retryEnvelope,
                cancellationToken: cancellationToken);
            await channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken);
        }
        catch (Exception pubEx)
        {
            _logger.LogWarning(pubEx, "No se pudo publicar en cola retry para {Queue}; reencolando entrega original.", queueName);
            try { await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: true, cancellationToken); } catch { /* canal cerrado */ }
        }
    }
}
