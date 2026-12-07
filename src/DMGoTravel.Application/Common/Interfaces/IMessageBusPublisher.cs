namespace DMGoTravel.Application.Common.Interfaces;

/// <summary>
/// Puerto de publicación de eventos asíncronos aguas abajo del Outbox transaccional (ADR-018).
/// Solo transporta identificadores de referencia ligeros y metadatos de correlación, nunca secretos ni PII sensible.
/// </summary>
public interface IMessageBusPublisher
{
    bool IsAsynchronousBrokerEnabled { get; }

    void SignalOutboxPendingWork();

    Task PublishAsync<TPayload>(
        string routingKey,
        string eventType,
        TPayload payload,
        string? correlationId = null,
        CancellationToken cancellationToken = default);
}
