# Data Model: Caché Distribuida (Redis) y Colas Asíncronas (RabbitMQ)

## Guiding Constraint

**Zero breaking changes to PostgreSQL business tables or `DMGoTravel.Domain` entities.** Existing tables (`NotificationDelivery`, `PendingAuditEntry`, `Reservation`, `Offer`, `Hotel`, `MobilityItem`) remain the single source of truth. Optional non-breaking columns (only if needed for outbox relay tracking) are kept minimal and backward-compatible.

---

## 1. Redis Key & Data Model (Descriptive Public Reads Only)

> **STRICT `RP06` EXCLUSION**: Never store `TourDeparture` available seats, `RoomInventoryNight`, `Reservation`, `PaymentAttempt`, `RefundCase`, `IdempotencyRecord`, `RefreshToken`, `AuditLog`, or user PII/secrets in Redis.

| Key Pattern | Redis Type | TTL | Value Schema | Invalidated By |
|---|---|---|---|---|
| `dmgo:v1:catalog:epoch` | `STRING` (int64) | None (persistent counter) | Monotonic version integer (`1`, `2`, ...) | `ICacheInvalidator.InvalidateCatalog()` (`INCR`) |
| `dmgo:v1:catalog:list:{type}:e{epoch}:{filterHash}` | `STRING` (JSON) | `Caching:PublicCatalogTtlSeconds` (default `30s`) | Serialized public `CatalogListDto` (non-sensitive descriptive cards only) | Automatically orphaned on `epoch` increment + short TTL |
| `dmgo:v1:mobility:epoch` | `STRING` (int64) | None (persistent counter) | Monotonic version integer | `ICacheInvalidator.InvalidateMobility()` (`INCR`) |
| `dmgo:v1:mobility:active:e{epoch}` | `STRING` (JSON) | `Caching:PublicCatalogTtlSeconds` (default `30s`) | Serialized `IReadOnlyList<MobilityItemDto>` | Automatically orphaned on `epoch` increment + short TTL |
| `dmgo:v1:hotels:epoch` | `STRING` (int64) | None (persistent counter) | Monotonic version integer | `ICacheInvalidator.InvalidateHotels()` (`INCR`) |
| `dmgo:v1:hotels:public:e{epoch}` | `STRING` (JSON) | `Caching:PublicCatalogTtlSeconds` (default `30s`) | Serialized public `IReadOnlyList<PublicHotelDto>` showcase | Automatically orphaned on `epoch` increment + short TTL |

---

## 2. RabbitMQ Message Envelope Schema

All messages published to RabbitMQ use UTF-8 JSON (`content_type = "application/json"`, `delivery_mode = 2` persistent) carrying **only lightweight reference identifiers and tracing metadata — zero PAN/CVV, zero passwords, zero auth tokens**:

```json
{
  "messageId": "guid",
  "eventType": "notification.dispatch.requested | audit.pending.recovery | reservation.expiry.check",
  "schemaVersion": 1,
  "correlationId": "trace-or-correlation-id",
  "occurredAtUtc": "2026-12-06T15:00:00Z",
  "attempt": 1,
  "payload": {
    "deliveryPublicId": "guid (for notification.dispatch.requested)",
    "pendingAuditId": 123,
    "triggeredAtUtc": "2026-12-06T15:00:00Z"
  }
}
```

## 3. PostgreSQL Outbox Compatibility (Optional Relay Marker)

- **`NotificationDelivery`** (`004`): Already stores `Status` (`pending`, `sent`, `delivered`, `failed`, `bounced`), `RetryCount`, `NextRetryAtUtc`, `CorrelationId`. `OutboxRelayWorker` queries `Status == "pending"` and `(NextRetryAtUtc == null || NextRetryAtUtc <= nowUtc)` and transitions or tracks relay dispatch without breaking existing columns (optionally adding nullable `QueuedAtUtc` via an additive EF Core migration `AddOutboxQueuedTimestamps` so the relay does not republish in-flight messages during the short dispatch window, while reconciling any stale `QueuedAtUtc` older than 60s).
- **`PendingAuditEntry`** (`010`): Already stores `Status` (`pending`, `recovered`, `failed`), `RetryCount`, `MaxRetries` (5), `NextRetryAtUtc`. Same additive nullable `QueuedAtUtc` prevents duplicate relay bursts while preserving reconciliation.
- **`Reservation`** (`001`/`003`): Unchanged; `ReservationExpiryWorker` checks/publishes `reservation.expiry.check` trigger messages on schedule and `RabbitMqReservationExpiryConsumer` executes existing `ProcessExpiredReservationsCommand` idempotently.
