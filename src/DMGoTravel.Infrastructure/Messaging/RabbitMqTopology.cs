using RabbitMQ.Client;

namespace DMGoTravel.Infrastructure.Messaging;

public static class RabbitMqTopology
{
    public const string NotificationRoutingKey = "notification.dispatch.requested";
    public const string AuditRecoveryRoutingKey = "audit.pending.recovery";
    public const string ReservationExpiryRoutingKey = "reservation.expiry.check";

    public const string NotificationEventType = "notification.dispatch.requested";
    public const string AuditRecoveryEventType = "audit.pending.recovery";
    public const string ReservationExpiryEventType = "reservation.expiry.check";

    public static string NotificationQueue(MessagingOptions options) =>
        $"{options.QueuePrefix}dmgo.notifications.dispatch";

    public static string NotificationRetryQueue(MessagingOptions options) =>
        $"{NotificationQueue(options)}.retry";

    public static string NotificationDlq(MessagingOptions options) =>
        $"{NotificationQueue(options)}.dlq";

    public static string AuditRecoveryQueue(MessagingOptions options) =>
        $"{options.QueuePrefix}dmgo.audit.recovery";

    public static string AuditRecoveryRetryQueue(MessagingOptions options) =>
        $"{AuditRecoveryQueue(options)}.retry";

    public static string AuditRecoveryDlq(MessagingOptions options) =>
        $"{AuditRecoveryQueue(options)}.dlq";

    public static string ReservationExpiryQueue(MessagingOptions options) =>
        $"{options.QueuePrefix}dmgo.reservations.expiry";

    public static string ReservationExpiryRetryQueue(MessagingOptions options) =>
        $"{ReservationExpiryQueue(options)}.retry";

    public static string ReservationExpiryDlq(MessagingOptions options) =>
        $"{ReservationExpiryQueue(options)}.dlq";

    public static async Task EnsureDeclaredAsync(
        IChannel channel,
        MessagingOptions options,
        CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(
            exchange: options.ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: options.RetryExchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: options.DeadLetterExchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await DeclarePipelineAsync(
            channel,
            options,
            primaryQueue: NotificationQueue(options),
            retryQueue: NotificationRetryQueue(options),
            dlq: NotificationDlq(options),
            routingKey: NotificationRoutingKey,
            retryTtlMs: Math.Max(100, options.NotificationRetryTtlMs),
            cancellationToken);

        await DeclarePipelineAsync(
            channel,
            options,
            primaryQueue: AuditRecoveryQueue(options),
            retryQueue: AuditRecoveryRetryQueue(options),
            dlq: AuditRecoveryDlq(options),
            routingKey: AuditRecoveryRoutingKey,
            retryTtlMs: Math.Max(100, options.AuditRetryTtlMs),
            cancellationToken);

        await DeclarePipelineAsync(
            channel,
            options,
            primaryQueue: ReservationExpiryQueue(options),
            retryQueue: ReservationExpiryRetryQueue(options),
            dlq: ReservationExpiryDlq(options),
            routingKey: ReservationExpiryRoutingKey,
            retryTtlMs: Math.Max(100, options.ExpiryRetryTtlMs),
            cancellationToken);
    }

    private static async Task DeclarePipelineAsync(
        IChannel channel,
        MessagingOptions options,
        string primaryQueue,
        string retryQueue,
        string dlq,
        string routingKey,
        int retryTtlMs,
        CancellationToken cancellationToken)
    {
        var dlqRoutingKey = $"{primaryQueue}.dlq";
        var retryRoutingKey = $"{primaryQueue}.retry";

        await channel.QueueDeclareAsync(
            queue: dlq,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: dlq,
            exchange: options.DeadLetterExchangeName,
            routingKey: dlqRoutingKey,
            cancellationToken: cancellationToken);

        var primaryArgs = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = options.DeadLetterExchangeName,
            ["x-dead-letter-routing-key"] = dlqRoutingKey
        };

        await channel.QueueDeclareAsync(
            queue: primaryQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: primaryArgs,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: primaryQueue,
            exchange: options.ExchangeName,
            routingKey: routingKey,
            cancellationToken: cancellationToken);

        var retryArgs = new Dictionary<string, object?>
        {
            ["x-message-ttl"] = retryTtlMs,
            ["x-dead-letter-exchange"] = options.ExchangeName,
            ["x-dead-letter-routing-key"] = routingKey
        };

        await channel.QueueDeclareAsync(
            queue: retryQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: retryArgs,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: retryQueue,
            exchange: options.RetryExchangeName,
            routingKey: retryRoutingKey,
            cancellationToken: cancellationToken);
    }

    public static string RetryRoutingKeyFor(string primaryQueue) => $"{primaryQueue}.retry";
    public static string DlqRoutingKeyFor(string primaryQueue) => $"{primaryQueue}.dlq";
}
