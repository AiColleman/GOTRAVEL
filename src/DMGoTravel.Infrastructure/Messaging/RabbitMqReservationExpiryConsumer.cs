using System.Text;
using System.Text.Json;
using DMGoTravel.Application.Features.Reservations.ExpireReservations;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace DMGoTravel.Infrastructure.Messaging;

public sealed class RabbitMqReservationExpiryConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqConnectionProvider _connectionProvider;
    private readonly RabbitMqMessagePublisher _publisher;
    private readonly IOptions<MessagingOptions> _options;
    private readonly ILogger<RabbitMqReservationExpiryConsumer> _logger;

    public RabbitMqReservationExpiryConsumer(
        IServiceScopeFactory scopeFactory,
        RabbitMqConnectionProvider connectionProvider,
        RabbitMqMessagePublisher publisher,
        IOptions<MessagingOptions> options,
        ILogger<RabbitMqReservationExpiryConsumer> logger)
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

        var queueName = RabbitMqTopology.ReservationExpiryQueue(opts);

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
                await channel.BasicQosAsync(0, 1, global: false, stoppingToken);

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
                _logger.LogWarning(ex, "Consumidor RabbitMQ de vencimientos perdió el canal; reconectando.");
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
        MessageEnvelope<ReservationExpiryCheckPayload>? envelope;
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            envelope = JsonSerializer.Deserialize<MessageEnvelope<ReservationExpiryCheckPayload>>(
                json,
                RabbitMqMessagePublisher.JsonOptions);

            if (envelope?.Payload is null || envelope.Payload.TriggeredAtUtc == default)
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
            using var scope = _scopeFactory.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var result = await mediator.Send(new ProcessExpiredReservationsCommand(), cancellationToken);

            if (result.Cancelled > 0)
            {
                _logger.LogInformation(
                    "Consumidor RabbitMQ de vencimientos canceló {Cancelled} reservas pendientes vencidas.",
                    result.Cancelled);
            }

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            var attempt = Math.Max(1, envelope.Attempt);
            var maxAttempts = Math.Max(1, opts.ExpiryMaxRetries);
            if (attempt < maxAttempts)
            {
                _logger.LogWarning(ex, "Error temporal procesando vencimiento por cola (intento {Attempt}/{Max}); enviando a retry.", attempt, maxAttempts);
                try
                {
                    await _publisher.PublishEnvelopeAsync(
                        exchange: opts.RetryExchangeName,
                        routingKey: RabbitMqTopology.RetryRoutingKeyFor(queueName),
                        envelope: envelope with { Attempt = attempt + 1 },
                        cancellationToken: cancellationToken);
                    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken);
                }
                catch (Exception pubEx)
                {
                    _logger.LogWarning(pubEx, "No se pudo publicar vencimiento en cola retry; reencolando entrega original.");
                    try { await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken); } catch { /* canal cerrado */ }
                }
            }
            else
            {
                _logger.LogError(ex, "Error persistente procesando vencimiento por cola; enviando a DLQ.");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
            }
        }
    }
}
