# Phase 0 Research: RabbitMQ & Redis en Monolito Modular ASP.NET Core 10

## Technical Decisions

### 1. DTO-Level Distributed Caching (`IPublicReadCache`) vs EF Core Entity Caching
- **Decision**: Cache serialized Application read DTOs (`OfferListItemDto`, `MobilityItemDto`, `HotelListItemDto`) via `IPublicReadCache` inside `RedisPublicReadCache` (using `StackExchange.Redis` + `System.Text.Json`), paired with `ICacheInvalidator` (extended with `InvalidateHotels()`).
- **Rationale**: Currently `CatalogCachingDecorators.cs` caches EF Core Domain entities (`IReadOnlyList<Offer>`, `IReadOnlyList<MobilityItem>`) in `IMemoryCache`. Domain entities have `private set` and internal constructors and MUST NOT be polluted with serialization attributes. Caching flat immutable DTO records keeps `DMGoTravel.Domain` 100% untouched, avoids circular reference issues, shrinks Redis payload size, and guarantees `DMGoTravel.ArchitectureTests` passes with 0 violations.
- **Alternatives considered**:
  - Serializing EF Core entities directly into Redis (breaks encapsulation or forces `[JsonInclude]` into `DMGoTravel.Domain`).
  - Keeping `IMemoryCache` only (fails multi-instance invalidation when scaling backend replicas horizontally behind ALB/CloudFront in AWS Auto Scaling Group).

### 2. Multi-Instance Cache Invalidation Strategy (Direct Key Delete + Namespace Version/Epoch)
- **Decision**: Use deterministic namespaced keys (`dmgo:v1:catalog:epoch`, `dmgo:v1:mobility:epoch`, `dmgo:v1:hotels:epoch`) or direct key deletion (`dmgo:v1:catalog:active:tour`, `dmgo:v1:catalog:active:package`, `dmgo:v1:mobility:active`, `dmgo:v1:hotels:active`) triggered strictly **after** `IUnitOfWork.SaveChangesAsync` / transaction commit succeeds. For filtered catalog queries (`ListCatalogQuery`), include the current `catalog:epoch` integer in the cache key so incrementing the epoch atomically invalidates every filtered view across all instances in O(1) without ever running `KEYS *` or `SCAN`.
- **Rationale**: O(1) invalidation in Redis (`INCR dmgo:v1:catalog:epoch` + `DEL`), safe under high load, zero blocking Redis scans, and avoids stale writes from invalidating before DB commit.
- **Alternatives considered**: Redis `KEYS *` pattern delete (O(N) blocking anti-pattern in production Redis); Redis Pub/Sub only (can miss invalidations during brief network blips, whereas epoch key in Redis is self-healing).

### 3. Fail-Open Resilience for Redis (`AC02`, `RP06`)
- **Decision**: Configure `StackExchange.Redis` with `AbortOnConnectFail = false`, short operation timeout (`200 ms` default), and catch `RedisException` / `TimeoutException` inside `RedisPublicReadCache` and `RedisCacheInvalidator`, logging a structured warning and falling through directly to PostgreSQL.
- **Rationale**: A Redis hiccup must NEVER break public catalog browsing or block admin updates. Combined with `RP06` (bookings/inventory always bypass cache), core revenue flows remain 100% unaffected.
- **Alternatives considered**: Letting Redis exceptions bubble as HTTP 500 (violates `AC02`).

### 4. Direct `RabbitMQ.Client` v7 (Async-First) vs Heavy Messaging Frameworks
- **Decision**: Use the official Apache-2.0/MIT dual-licensed `RabbitMQ.Client` v7.1.x directly inside `DMGoTravel.Infrastructure/Messaging/` (native `async`/`await` `IChannel`, publisher confirms, `BasicQos`, explicit `BasicAck`/`BasicNack`).
- **Rationale**: Avoids commercial licensing constraints (e.g., MassTransit v9 commercial licensing or NServiceBus), keeps total control over queue topology/DLQs/headers, and has minimal dependency footprint on .NET 10.
- **Alternatives considered**: MassTransit (licensing/abstraction overhead for 3 well-defined queues); Hangfire over Redis (couples job queue to volatile cache instead of durable AMQP broker).

### 5. Transactional Outbox + RabbitMQ + Retry Queues + Dead-Letter Queues (`ADR-008`, `AC02`)
- **Decision**: Retain PostgreSQL as the transactional outbox (`NotificationDelivery`, `PendingAuditEntry`, `Reservation`), add a lightweight `OutboxRelayWorker` that publishes lightweight reference envelopes (`DeliveryPublicId`, `PendingAuditId`, `TriggerTimestamp`) with `DeliveryMode = Persistent` (`2`) and publisher confirms to RabbitMQ topic exchange `dmgo.events`, and configure per-queue retry backoff via TTL-based retry queues (`*.retry` → dead-letter back to `dmgo.events`) capped by `x-death` / `AttemptCount` before routing permanently failed or malformed messages to `dmgo.dlx` → `*.dlq`.
- **Rationale**:
  - Guarantees **at-least-once** delivery with **zero message loss** even if RabbitMQ is down during a payment confirmation webhook.
  - Consumers never receive secrets or full PII blobs — they load authoritative state from PostgreSQL by GUID, verify idempotency (`Status == Pending`), and execute the exact existing Application handler.
  - Maintains `InProcess` mode (`Messaging:Provider = "InProcess"`) so existing `NotificationDispatchWorker`, `PendingAuditRecoveryWorker`, and `ReservationExpiryWorker` keep running in offline tests without RabbitMQ.
- **Alternatives considered**: Publishing directly to RabbitMQ inside HTTP handlers without Outbox (dual-write bug: loses emails/audit if broker fails after DB commit or publishes ghost events if DB rolls back).
