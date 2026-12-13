using RabbitMQ.Client;

namespace DMGoTravel.Infrastructure.Messaging;

public sealed record QueuePipelineDescriptor(
    string Key,
    string DisplayName,
    string RoutingKey,
    string PrimaryQueue,
    string RetryQueue,
    string DlqQueue,
    string? DelayedQueue = null);

public static class RabbitMqTopology
{
    public const string NotificationRoutingKey = "notification.dispatch.requested";
    public const string AuditRecoveryRoutingKey = "audit.pending.recovery";
    public const string ReservationExpiryRoutingKey = "reservation.expiry.check";
    public const string VoucherGenerationRoutingKey = "voucher.generation.requested";
    public const string ReservationReminderScheduleRoutingKey = "reservation.reminder.schedule";
    public const string ReservationReminderDueRoutingKey = "reservation.reminder.due";

    public const string NotificationEventType = "notification.dispatch.requested";
    public const string AuditRecoveryEventType = "audit.pending.recovery";
    public const string ReservationExpiryEventType = "reservation.expiry.check";
    public const string VoucherGenerationEventType = "voucher.generation.requested";
    public const string ReservationReminderScheduleEventType = "reservation.reminder.schedule";
    public const string ReservationReminderDueEventType = "reservation.reminder.due";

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

    public static string VoucherGenerationQueue(MessagingOptions options) =>
        $"{options.QueuePrefix}dmgo.documents.voucher";

    public static string VoucherGenerationRetryQueue(MessagingOptions options) =>
        $"{VoucherGenerationQueue(options)}.retry";

    public static string VoucherGenerationDlq(MessagingOptions options) =>
        $"{VoucherGenerationQueue(options)}.dlq";

    public static string ReservationReminderQueue(MessagingOptions options) =>
        $"{options.QueuePrefix}dmgo.reservations.reminder";

    public static string ReservationReminderRetryQueue(MessagingOptions options) =>
        $"{ReservationReminderQueue(options)}.retry";

    public static string ReservationReminderDlq(MessagingOptions options) =>
        $"{ReservationReminderQueue(options)}.dlq";

    public static string ReservationReminderDelayQueue(MessagingOptions options) =>
        $"{ReservationReminderQueue(options)}.delay";

    public static IReadOnlyList<QueuePipelineDescriptor> GetPipelines(MessagingOptions options) =>
    [
        new(
            Key: "notifications",
            DisplayName: "Notificaciones Transaccionales (Outbox -> Resend)",
            RoutingKey: NotificationRoutingKey,
            PrimaryQueue: NotificationQueue(options),
            RetryQueue: NotificationRetryQueue(options),
            DlqQueue: NotificationDlq(options)),
        new(
            Key: "audit",
            DisplayName: "Recuperación de Auditoría Pendiente",
            RoutingKey: AuditRecoveryRoutingKey,
            PrimaryQueue: AuditRecoveryQueue(options),
            RetryQueue: AuditRecoveryRetryQueue(options),
            DlqQueue: AuditRecoveryDlq(options)),
        new(
            Key: "expiry",
            DisplayName: "Expiración y Liberación de Cupos (15m + 5m)",
            RoutingKey: ReservationExpiryRoutingKey,
            PrimaryQueue: ReservationExpiryQueue(options),
            RetryQueue: ReservationExpiryRetryQueue(options),
            DlqQueue: ReservationExpiryDlq(options)),
        new(
            Key: "vouchers",
            DisplayName: "Generación Asíncrona de Voucher Oficial QR",
            RoutingKey: VoucherGenerationRoutingKey,
            PrimaryQueue: VoucherGenerationQueue(options),
            RetryQueue: VoucherGenerationRetryQueue(options),
            DlqQueue: VoucherGenerationDlq(options)),
        new(
            Key: "reminders",
            DisplayName: "Recordatorio Pre-Expiración (Cola Diferida 10m)",
            RoutingKey: ReservationReminderDueRoutingKey,
            PrimaryQueue: ReservationReminderQueue(options),
            RetryQueue: ReservationReminderRetryQueue(options),
            DlqQueue: ReservationReminderDlq(options),
            DelayedQueue: ReservationReminderDelayQueue(options))
    ];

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

        await DeclarePipelineAsync(
            channel,
            options,
            primaryQueue: VoucherGenerationQueue(options),
            retryQueue: VoucherGenerationRetryQueue(options),
            dlq: VoucherGenerationDlq(options),
            routingKey: VoucherGenerationRoutingKey,
            retryTtlMs: Math.Max(100, options.VoucherRetryTtlMs),
            cancellationToken);

        await DeclarePipelineAsync(
            channel,
            options,
            primaryQueue: ReservationReminderQueue(options),
            retryQueue: ReservationReminderRetryQueue(options),
            dlq: ReservationReminderDlq(options),
            routingKey: ReservationReminderDueRoutingKey,
            retryTtlMs: Math.Max(100, options.ReminderRetryTtlMs),
            cancellationToken);

        var delayArgs = new Dictionary<string, object?>
        {
            ["x-message-ttl"] = Math.Max(100, options.ReminderDelayTtlMs),
            ["x-dead-letter-exchange"] = options.ExchangeName,
            ["x-dead-letter-routing-key"] = ReservationReminderDueRoutingKey
        };

        var delayQueue = ReservationReminderDelayQueue(options);
        await channel.QueueDeclareAsync(
            queue: delayQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: delayArgs,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: delayQueue,
            exchange: options.ExchangeName,
            routingKey: ReservationReminderScheduleRoutingKey,
            cancellationToken: cancellationToken);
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
