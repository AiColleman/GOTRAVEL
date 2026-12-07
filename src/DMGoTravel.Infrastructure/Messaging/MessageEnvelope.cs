namespace DMGoTravel.Infrastructure.Messaging;

public sealed record MessageEnvelope<TPayload>(
    Guid MessageId,
    string EventType,
    int SchemaVersion,
    string? CorrelationId,
    DateTime OccurredAtUtc,
    int Attempt,
    TPayload Payload);

public sealed record NotificationDispatchPayload(Guid DeliveryPublicId);

public sealed record PendingAuditRecoveryPayload(long PendingAuditId);

public sealed record ReservationExpiryCheckPayload(DateTime TriggeredAtUtc);
