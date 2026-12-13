namespace DMGoTravel.Infrastructure.Messaging;

public sealed class MessagingOptions
{
    public const string MessagingSectionName = "Messaging";
    public const string RabbitMqSectionName = "RabbitMq";

    public string Provider { get; set; } = "InProcess";
    public int OutboxRelayPollSeconds { get; set; } = 2;

    public string ConnectionString { get; set; } = string.Empty;
    public string ExchangeName { get; set; } = "dmgo.events";
    public string RetryExchangeName { get; set; } = "dmgo.retry";
    public string DeadLetterExchangeName { get; set; } = "dmgo.dlx";
    public ushort PrefetchCount { get; set; } = 10;
    public int MaxRetries { get; set; } = 5;
    public int ExpiryMaxRetries { get; set; } = 3;

    public int NotificationRetryTtlMs { get; set; } = 15_000;
    public int AuditRetryTtlMs { get; set; } = 30_000;
    public int ExpiryRetryTtlMs { get; set; } = 10_000;
    public int VoucherRetryTtlMs { get; set; } = 10_000;
    public int ReminderRetryTtlMs { get; set; } = 15_000;

    /// <summary>
    /// Retardo TTL de la cola diferida de recordatorio pre-expiración (por defecto 10 minutos = 600000 ms).
    /// </summary>
    public int ReminderDelayTtlMs { get; set; } = 600_000;

    public string QueuePrefix { get; set; } = string.Empty;

    public bool IsRabbitMqEnabled =>
        string.Equals(Provider, "RabbitMq", StringComparison.OrdinalIgnoreCase);
}
