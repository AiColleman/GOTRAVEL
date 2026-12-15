# Implementation Plan: Sistema de Colas Asíncronas (RabbitMQ) y Caché Distribuida (Redis)

**Branch**: `014-rabbitmq-redis-infra` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/014-rabbitmq-redis-infra/spec.md`

## Summary

Integrates **Redis 7+** (distributed read cache with multi-instance invalidation and fail-open fallback) and **RabbitMQ 4+** (durable topic exchange, retry queues with TTL backoff, Dead-Letter Queues, and idempotent consumers downstream of the existing PostgreSQL Transactional Outbox) into the DMGOTRAVEL ASP.NET Core 10 Modular Monolith **without altering any business rules, domain entities, or `/api/v1` contracts across `001`–`013`**. All Redis and RabbitMQ SDK dependencies live strictly inside `DMGoTravel.Infrastructure`, behind Application ports (`IPublicReadCache`, `ICacheInvalidator`, `IMessageBusPublisher`) with an automatic `InProcess` / `IMemoryCache` mode so all 120 existing xUnit tests continue passing offline without external infrastructure.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend (no frontend code changes required — existing `/api/v1` contracts remain 100% unchanged)

**Primary Dependencies**:
- Existing: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, EF Core 10.0.1, Npgsql 10.0.3
- New (strictly in `DMGoTravel.Infrastructure.csproj`): `StackExchange.Redis` (2.8.x), `RabbitMQ.Client` (7.1.x, native async AMQP 0-9-1)

**Storage & Infrastructure**:
- PostgreSQL 16 (unchanged authoritative source of truth for all transactional data & Outbox tables)
- Redis 7 (`redis:7-alpine` in `docker-compose.yml`) — descriptive public DTO read cache + multi-instance invalidation
- RabbitMQ 4 (`rabbitmq:4-management-alpine` in `docker-compose.yml`) — durable async messaging, retry backoff queues, DLQs

**Testing**: xUnit v3 (`DMGoTravel.Domain.Tests`, `DMGoTravel.ArchitectureTests`, `DMGoTravel.Api.IntegrationTests` + new `RedisCacheIntegrationTests` and `RabbitMqQueueIntegrationTests`), Grafana k6 (`tests/k6/baseline-ac01.js`, `tests/k6/load-2000vu.js`)

**Target Platform**: Linux Docker container (Amazon EC2 `us-east-2`, `ADR-020`; Redis/RabbitMQ as evolutionary components via ElastiCache / Amazon MQ) + Docker Compose local orchestration

**Project Type**: Backend Modular Monolith infrastructure evolution (zero breaking changes to React SPA `frontend-peru-premium/`)

**Performance Goals**:
- Public catalog/mobility/hotel reads via Redis: `p95 ≤ 150 ms` baseline, `0.00%` HTTP 5xx under Redis outage (fail-open timeout `≤ 200 ms`)
- Notification dispatch latency via RabbitMQ: `≤ 2 s` from outbox commit (vs up to 30 s polling)
- Reservation expiry via RabbitMQ: maintains `≤ 60 s` SLA (`DEC-034`) with `0` double releases under concurrent consumers

**Constraints**:
- Zero changes to `DMGoTravel.Domain` entities or business invariants (`0` external NuGet references in `Domain` and `Application` — verified by `CleanArchitectureTests`)
- Strict `RP06` compliance: Redis NEVER caches departure seats, `RoomInventoryNight`, `Reservation`, `PaymentAttempt`, `RefundCase`, `IdempotencyRecord`, or `AuditLog`
- Zero secrets, PAN/CVV, passwords, or auth tokens in Redis values or RabbitMQ payloads (`RN-18`, `RS02`)
- Configurable fallback (`Caching:Provider = "Memory" | "Redis"`, `Messaging:Provider = "InProcess" | "RabbitMq"`) preserving zero-dependency CI/test execution (`AC11`)

**Scale/Scope**: Touches `DMGoTravel.Application` (ports + read-query cache integration + post-commit publish hooks), `DMGoTravel.Infrastructure` (Redis & RabbitMQ adapters, Outbox relay, AMQP consumers, health probes), `DMGoTravel.Api` (`/health` enrichment + `appsettings.json`), `docker-compose.yml`, `.env.example`, `docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md` (`ADR-018`, `ADR-019`), and new integration tests

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `StackExchange.Redis` and `RabbitMQ.Client` referenced exclusively in `DMGoTravel.Infrastructure.csproj`; `Domain` remains untouched with 0 dependencies; monolith remains a single deployable process.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Pricing, snapshots, and `PEN` calculations remain 100% untouched in PostgreSQL/Domain.
- **III. Transactional Concurrency & Zero Overselling**: PASS — Redis caches ONLY serialized public read DTOs (`catalog`, `mobility`, `hotels` showcase) with post-commit multi-instance invalidation and fail-open fallback; critical availability and bookings bypass Redis completely (`RP06`).
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — RabbitMQ consumers invoke existing idempotent Application commands/handlers checking authoritative PostgreSQL state (`NotificationDelivery.Status`, `Reservation.Status`, `ReservationHold.State`, `PendingAuditEntry.Status`).
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — No PAN/CVV, passwords, tokens, or private user PII ever enter Redis or RabbitMQ; messages carry lightweight GUID references + `CorrelationId`.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — PostgreSQL Outbox commits first; `OutboxRelay` publishes to RabbitMQ with retry TTL queues + DLQs; broker outage preserves outbox rows until reconnect; `InProcess` mode keeps existing `BackgroundService` workers working cleanly.
- **VII. Testability & Spec-Driven Traceability**: PASS — Existing 120 xUnit tests run unchanged in `Memory`/`InProcess` mode; new dedicated tests verify live Redis hit/invalidation/fail-open and RabbitMQ delivery/redelivery-idempotency/DLQ.

## Project Structure

### Documentation (this feature)

```text
specs/014-rabbitmq-redis-infra/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── messaging-and-cache-contract.md
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root — planned additions & minimal touch-points)

```text
docs/01-analisis-de-sistema/
└── 07-desiciones-arquitectonicas.md          # Append ADR-018 (RabbitMQ) & ADR-019 (Redis)

docker-compose.yml                             # Add redis:7-alpine & rabbitmq:4-management-alpine
.env.example                                   # Document Redis__* and RabbitMq__* env vars

src/
├── DMGoTravel.Application/
│   ├── Common/Interfaces/
│   │   ├── ICacheInvalidator.cs               # Extend with InvalidateHotels()
│   │   ├── IPublicReadCache.cs                # NEW: DTO-level async read cache port
│   │   ├── IMessageBusPublisher.cs            # NEW: async event publishing port
│   │   └── IInfrastructureHealthProbe.cs      # NEW: lightweight Redis/RabbitMQ health port
│   └── Features/
│       ├── Catalog/ListCatalog/ListCatalogQuery.cs                # Use IPublicReadCache for descriptive public DTOs
│       ├── Hotels/Public/PublicHotelHandlers.cs                   # Use IPublicReadCache for public hotel showcase
│       ├── Hotels/Admin/AdminHotelHandlers.cs                     # Call ICacheInvalidator.InvalidateHotels()
│       ├── Media/MediaHandlers.cs                                 # Call ICacheInvalidator.InvalidateHotels() on hotel image changes
│       ├── Mobility/ListPublicMobility/ListPublicMobilityQuery.cs # Use IPublicReadCache for public mobility DTOs
│       └── Notifications/
│           ├── NotificationHandlers.cs                            # Support single-delivery dispatch command for AMQP consumer
│           └── ReservationEmailNotifier.cs                        # Optionally notify relay after outbox persist
├── DMGoTravel.Infrastructure/
│   ├── DMGoTravel.Infrastructure.csproj       # Add StackExchange.Redis + RabbitMQ.Client
│   ├── DependencyInjection.cs                 # Switchable Memory/Redis + InProcess/RabbitMq DI registration
│   ├── Persistence/Caching/
│   │   ├── CatalogCachingDecorators.cs        # Keep compatibility or delegate to unified ICacheInvalidator
│   │   ├── RedisCacheOptions.cs               # NEW: Redis connection, prefix, TTL, timeout, fail-open options
│   │   ├── MemoryPublicReadCache.cs           # NEW: IMemoryCache implementation of IPublicReadCache
│   │   └── RedisPublicReadCache.cs            # NEW: StackExchange.Redis implementation (fail-open + epoch/key invalidation)
│   ├── Messaging/                             # NEW folder
│   │   ├── MessagingOptions.cs                # Provider ("InProcess"|"RabbitMq"), host/URI, prefetch, retry limits
│   │   ├── MessageEnvelope.cs                 # Standardized JSON envelope (MessageId, EventType, CorrelationId, Payload)
│   │   ├── RabbitMqTopology.cs                # Exchanges, primary/retry/DLQ queue declarations & routing keys
│   │   ├── RabbitMqConnectionProvider.cs      # Resilient singleton connection + automatic recovery
│   │   ├── RabbitMqMessagePublisher.cs        # Publisher confirms + persistent deliveryMode=2
│   │   ├── NoOpMessageBusPublisher.cs         # Used in InProcess mode
│   │   ├── OutboxRelayWorker.cs               # BackgroundService polling PostgreSQL Outbox -> RabbitMQ
│   │   ├── RabbitMqNotificationConsumer.cs    # Consumes dmgo.notifications.dispatch -> idempotent dispatch
│   │   ├── RabbitMqPendingAuditConsumer.cs    # Consumes dmgo.audit.recovery -> RecoverPendingAuditCommand
│   │   └── RabbitMqReservationExpiryConsumer.cs # Consumes dmgo.reservations.expiry -> ProcessExpiredReservationsCommand
│   └── Services/
│       ├── InfrastructureHealthProbe.cs       # NEW: probes PostgreSQL, Redis, RabbitMQ status
│       ├── NotificationDispatchWorker.cs      # Active in InProcess mode (or backup reconciliation)
│       ├── PendingAuditRecoveryWorker.cs      # Active in InProcess mode (or backup reconciliation)
│       └── ReservationExpiryWorker.cs         # Publishes expiry trigger to RabbitMQ (RabbitMq mode) or executes directly (InProcess)
└── DMGoTravel.Api/
    ├── Program.cs                             # Enrich GET /health backward-compatibly with dependencies status
    └── appsettings.json                       # Add Caching:Provider, Redis:*, Messaging:*, RabbitMq:* defaults

tests/
├── DMGoTravel.ArchitectureTests/CleanArchitectureTests.cs  # Assert Domain & Application have 0 Redis/RabbitMQ refs
└── DMGoTravel.Api.IntegrationTests/
    ├── RedisCacheIntegrationTests.cs          # NEW: hit/miss, multi-instance invalidation, fail-open, RP06 bypass
    └── RabbitMqQueueIntegrationTests.cs       # NEW: outbox relay, idempotent redelivery, retry->DLQ, expiry <=60s
```

**Structure Decision**: Keeping all Redis and RabbitMQ packages, serialization, connection management, topology declarations, and AMQP consumers strictly inside `DMGoTravel.Infrastructure` behind narrow Application ports preserves 100% of existing business logic, domain entities, and `/api/v1` endpoints while enabling horizontal scaling across multiple backend instances.

## Complexity Tracking

No constitution violations (Constitution v1.1.0 explicitly authorizes Redis distributed cache and RabbitMQ asynchronous messaging under Principles I, III, IV, V, VI, and VII, contingent on documenting `ADR-018` and `ADR-019` during implementation).
