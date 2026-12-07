# Messaging, Cache & Health Contract: RabbitMQ + Redis Infrastructure

## 1. Backward Compatibility of `/api/v1` Contracts

- **ZERO changes** to any existing route, request payload, response schema, status code, or `ProblemDetails` error in `sdd/diseno/openapi/dmgo-api-v1.yaml` (`001`–`013`).
- `GET /health` preserves all existing fields (`status`, `service`, `version`, `timestamp`) and adds an additive `dependencies` object:

```json
{
  "status": "Healthy",
  "service": "DMGoTravel.Api",
  "version": "0.1.0-alpha",
  "timestamp": "2026-12-06T15:00:00Z",
  "dependencies": {
    "postgres": { "status": "Healthy" },
    "cache": { "provider": "Redis", "status": "Healthy" },
    "messaging": { "provider": "RabbitMq", "status": "Healthy" }
  }
}
```

> When `cache` is unreachable (fail-open) or `messaging` is temporarily reconnecting while PostgreSQL is healthy, `status` reports `"Degraded"` (HTTP `200 OK` so readiness/liveness doesn't kill live booking traffic while alerting monitors). If PostgreSQL is down, HTTP `503 Service Unavailable`.

---

## 2. RabbitMQ Exchange, Queue & Dead-Letter Topology

### Exchanges (Durable)
| Exchange | Type | Purpose |
|---|---|---|
| `dmgo.events` | `topic` | Main business-outbox event exchange |
| `dmgo.retry` | `direct` | Holds delayed retry messages with per-queue TTL dead-lettering back to `dmgo.events` |
| `dmgo.dlx` | `direct` | Dead-Letter Exchange for exhausted retries or malformed poison messages |

### Queues & Routing Keys (All Durable)
| Primary Queue | Routing Key (`dmgo.events`) | Retry Queue (TTL -> `dmgo.events`) | Dead-Letter Queue (`dmgo.dlx`) | Consumer & Max Retries |
|---|---|---|---|---|
| `dmgo.notifications.dispatch` | `notification.dispatch.requested` | `dmgo.notifications.dispatch.retry` (TTL `15s`) | `dmgo.notifications.dispatch.dlq` | `RabbitMqNotificationConsumer` (max 5 attempts; on DLQ opens `NotificationIncident`) |
| `dmgo.audit.recovery` | `audit.pending.recovery` | `dmgo.audit.recovery.retry` (TTL `30s`) | `dmgo.audit.recovery.dlq` | `RabbitMqPendingAuditConsumer` (max 5 attempts; aligns with `PendingAuditEntry.MaxRetries`) |
| `dmgo.reservations.expiry` | `reservation.expiry.check` | `dmgo.reservations.expiry.retry` (TTL `10s`) | `dmgo.reservations.expiry.dlq` | `RabbitMqReservationExpiryConsumer` (max 3 attempts; respects `≤ 60s` SLA) |

### Consumer QoS & Acknowledgement Contract
- **Prefetch**: `BasicQos(prefetchSize: 0, prefetchCount: 10, global: false)` (configurable via `RabbitMq:PrefetchCount`).
- **Success or Idempotent Duplicate**: `BasicAck(deliveryTag, multiple: false)`.
- **Transient Failure (attempts < max)**: Publish incremented `attempt` to `dmgo.retry` (with matching routing key) and `BasicAck` original, OR dead-letter with retry header.
- **Exhausted Retries or Malformed JSON (`JsonException`)**: `BasicNack(deliveryTag, multiple: false, requeue: false)` → automatically routes to `dmgo.dlx` → `*.dlq` with `x-correlation-id` and error reason headers.

---

## 3. Application Ports Contract (`DMGoTravel.Application`)

```csharp
// src/DMGoTravel.Application/Common/Interfaces/IPublicReadCache.cs
public interface IPublicReadCache
{
    Task<T?> GetAsync<T>(string scope, string keySuffix, CancellationToken cancellationToken = default) where T : class;
    Task SetAsync<T>(string scope, string keySuffix, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default) where T : class;
}

// src/DMGoTravel.Application/Common/Interfaces/ICacheInvalidator.cs
public interface ICacheInvalidator
{
    void InvalidateCatalog();
    void InvalidateMobility();
    void InvalidateHotels(); // additive method
}

// src/DMGoTravel.Application/Common/Interfaces/IMessageBusPublisher.cs
public interface IMessageBusPublisher
{
    Task PublishAsync<TPayload>(
        string routingKey,
        string eventType,
        TPayload payload,
        string? correlationId = null,
        CancellationToken cancellationToken = default);
}
```

---

## 4. Configuration Contract (`appsettings.json` / Environment Variables)

```json
{
  "Caching": {
    "Provider": "Memory",
    "EnablePublicCatalogCache": true,
    "PublicCatalogTtlSeconds": 30
  },
  "Redis": {
    "ConnectionString": "",
    "InstancePrefix": "dmgo:v1:",
    "OperationTimeoutMs": 200
  },
  "Messaging": {
    "Provider": "InProcess",
    "OutboxRelayPollSeconds": 2
  },
  "RabbitMq": {
    "ConnectionString": "",
    "ExchangeName": "dmgo.events",
    "PrefetchCount": 10,
    "MaxRetries": 5
  }
}
```

- **Default values (`Memory` + `InProcess`)** guarantee 100% backward compatibility with existing tests and minimal local runs.
- Setting `Caching__Provider=Redis` + `Redis__ConnectionString=...` and `Messaging__Provider=RabbitMq` + `RabbitMq__ConnectionString=amqp://...` activates full distributed Redis + RabbitMQ mode.
