using System.Text;
using System.Text.Json;
using DMGoTravel.Application.Features.Notifications;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace DMGoTravel.Infrastructure.Messaging;

public sealed class RabbitMqNotificationConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqConnectionProvider _connectionProvider;
    private readonly RabbitMqMessagePublisher _publisher;
    private readonly IOptions<MessagingOptions> _options;
    private readonly ILogger<RabbitMqNotificationConsumer> _logger;

    public RabbitMqNotificationConsumer(
        IServiceScopeFactory scopeFactory,
        RabbitMqConnectionProvider connectionProvider,
        RabbitMqMessagePublisher publisher,
        IOptions<MessagingOptions> options,
        ILogger<RabbitMqNotificationConsumer> logger)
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

        var queueName = RabbitMqTopology.NotificationQueue(opts);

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
                _logger.LogWarning(ex, "Consumidor RabbitMQ de notificaciones perdió el canal; reintentando conexión.");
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
        MessageEnvelope<NotificationDispatchPayload>? envelope;
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            envelope = JsonSerializer.Deserialize<MessageEnvelope<NotificationDispatchPayload>>(
                json,
                RabbitMqMessagePublisher.JsonOptions);

            if (envelope?.Payload is null || envelope.Payload.DeliveryPublicId == Guid.Empty)
            {
                _logger.LogWarning("Mensaje malformado en {Queue}; enviando a DLQ.", queueName);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
                return;
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "JSON inválido en {Queue}; rechazando hacia DLQ sin reencolar.", queueName);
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
                new DispatchNotificationByIdCommand(envelope.Payload.DeliveryPublicId, attempt, maxAttempts),
                cancellationToken);

            switch (outcome)
            {
                case NotificationDispatchOutcome.Sent:
                case NotificationDispatchOutcome.AlreadyProcessed:
                    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken);
                    break;

                case NotificationDispatchOutcome.TransientFailureRetry when attempt < maxAttempts:
                    await TryPublishToRetryOrRequeueAsync(
                        channel,
                        queueName,
                        opts,
                        envelope with { Attempt = attempt + 1 },
                        ea.DeliveryTag,
                        cancellationToken);
                    break;

                default:
                    _logger.LogError(
                        "Notificación {DeliveryPublicId} agotó reintentos o no es recuperable ({Outcome}); enrutando a DLQ.",
                        envelope.Payload.DeliveryPublicId,
                        outcome);
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
                    break;
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            var attempt = Math.Max(1, envelope.Attempt);
            if (attempt < Math.Max(1, opts.MaxRetries))
            {
                _logger.LogWarning(
                    ex,
                    "Excepción transitoria procesando notificación {DeliveryPublicId} (intento {Attempt}); enviando a cola retry.",
                    envelope.Payload.DeliveryPublicId,
                    attempt);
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
                _logger.LogError(
                    ex,
                    "Excepción persistente procesando notificación {DeliveryPublicId}; enviando a DLQ.",
                    envelope.Payload.DeliveryPublicId);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
            }
        }
    }

    private async Task TryPublishToRetryOrRequeueAsync(
        IChannel channel,
        string queueName,
        MessagingOptions opts,
        MessageEnvelope<NotificationDispatchPayload> retryEnvelope,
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
            try { await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: true, cancellationToken); } catch { /* canal cerrado: RabbitMQ reencola automáticamente */ }
        }
    }
}
