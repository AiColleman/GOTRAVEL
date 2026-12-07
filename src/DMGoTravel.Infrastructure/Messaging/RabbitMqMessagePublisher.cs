using System.Text;
using System.Text.Json;
using DMGoTravel.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace DMGoTravel.Infrastructure.Messaging;

public sealed class RabbitMqMessagePublisher : IMessageBusPublisher
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RabbitMqConnectionProvider _connectionProvider;
    private readonly OutboxWakeupSignal _wakeupSignal;
    private readonly MessagingOptions _options;
    private readonly ILogger<RabbitMqMessagePublisher> _logger;

    public RabbitMqMessagePublisher(
        RabbitMqConnectionProvider connectionProvider,
        OutboxWakeupSignal wakeupSignal,
        IOptions<MessagingOptions> options,
        ILogger<RabbitMqMessagePublisher> logger)
    {
        _connectionProvider = connectionProvider;
        _wakeupSignal = wakeupSignal;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsAsynchronousBrokerEnabled => _options.IsRabbitMqEnabled;

    public void SignalOutboxPendingWork() => _wakeupSignal.Notify();

    public async Task PublishAsync<TPayload>(
        string routingKey,
        string eventType,
        TPayload payload,
        string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        await PublishEnvelopeAsync(
            exchange: _options.ExchangeName,
            routingKey: routingKey,
            envelope: new MessageEnvelope<TPayload>(
                MessageId: Guid.NewGuid(),
                EventType: eventType,
                SchemaVersion: 1,
                CorrelationId: correlationId,
                OccurredAtUtc: DateTime.UtcNow,
                Attempt: 1,
                Payload: payload),
            cancellationToken: cancellationToken);
    }

    internal async Task PublishEnvelopeAsync<TPayload>(
        string exchange,
        string routingKey,
        MessageEnvelope<TPayload> envelope,
        IDictionary<string, object?>? extraHeaders = null,
        CancellationToken cancellationToken = default)
    {
        var connection = await _connectionProvider.TryGetOpenConnectionAsync(cancellationToken)
            ?? throw new InvalidOperationException("RabbitMQ no se encuentra disponible para publicar el mensaje.");

        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, JsonOptions));
        var props = new BasicProperties
        {
            ContentType = "application/json",
            ContentEncoding = "utf-8",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = envelope.MessageId.ToString("D"),
            CorrelationId = envelope.CorrelationId ?? envelope.MessageId.ToString("N"),
            Type = envelope.EventType,
            Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
            Headers = new Dictionary<string, object?>
            {
                ["x-attempt"] = envelope.Attempt,
                ["x-schema-version"] = envelope.SchemaVersion,
                ["x-correlation-id"] = envelope.CorrelationId ?? string.Empty
            }
        };

        if (extraHeaders is not null)
        {
            foreach (var kv in extraHeaders)
            {
                props.Headers[kv.Key] = kv.Value;
            }
        }

        await channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: true,
            basicProperties: props,
            body: body,
            cancellationToken: cancellationToken);

        _logger.LogDebug(
            "Mensaje AMQP confirmado: MessageId={MessageId}, Exchange={Exchange}, RoutingKey={RoutingKey}, Attempt={Attempt}.",
            envelope.MessageId,
            exchange,
            routingKey,
            envelope.Attempt);
    }
}
