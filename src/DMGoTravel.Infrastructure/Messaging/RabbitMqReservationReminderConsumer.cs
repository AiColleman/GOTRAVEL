using System.Text;
using System.Text.Json;
using DMGoTravel.Application.Features.Reservations.Voucher;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace DMGoTravel.Infrastructure.Messaging;

public sealed class RabbitMqReservationReminderConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqConnectionProvider _connectionProvider;
    private readonly RabbitMqMessagePublisher _publisher;
    private readonly IOptions<MessagingOptions> _options;
    private readonly ILogger<RabbitMqReservationReminderConsumer> _logger;

    public RabbitMqReservationReminderConsumer(
        IServiceScopeFactory scopeFactory,
        RabbitMqConnectionProvider connectionProvider,
        RabbitMqMessagePublisher publisher,
        IOptions<MessagingOptions> options,
        ILogger<RabbitMqReservationReminderConsumer> logger)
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

        var queueName = RabbitMqTopology.ReservationReminderQueue(opts);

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
                _logger.LogWarning(ex, "Consumidor RabbitMQ de recordatorios perdió el canal; reintentando conexión.");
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
        MessageEnvelope<ReservationReminderMessage>? envelope;
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            envelope = JsonSerializer.Deserialize<MessageEnvelope<ReservationReminderMessage>>(
                json,
                RabbitMqMessagePublisher.JsonOptions);

            if (envelope?.Payload is null || envelope.Payload.ReservationPublicId == Guid.Empty)
            {
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
                return;
            }
        }
        catch (JsonException)
        {
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(
                new ProcessReservationReminderCommand(envelope.Payload.ReservationPublicId),
                cancellationToken);

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Se reencolará al cerrarse el canal
        }
        catch (Exception ex)
        {
            var attempt = Math.Max(1, envelope.Attempt);
            if (attempt < Math.Max(1, opts.MaxRetries))
            {
                try
                {
                    await _publisher.PublishEnvelopeAsync(
                        exchange: opts.RetryExchangeName,
                        routingKey: RabbitMqTopology.RetryRoutingKeyFor(queueName),
                        envelope: envelope with { Attempt = attempt + 1 },
                        cancellationToken: cancellationToken);
                    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken);
                    return;
                }
                catch (Exception pubEx)
                {
                    _logger.LogWarning(pubEx, "No se pudo republicar recordatorio a cola retry; reencolando.");
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken);
                    return;
                }
            }

            _logger.LogError(ex, "Recordatorio pre-expiración agotó reintentos; enviando a DLQ.");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken);
        }
    }
}
