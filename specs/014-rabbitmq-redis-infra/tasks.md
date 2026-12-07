---
description: "Actionable task list for implementing RabbitMQ queuing and Redis distributed caching while preserving DMGOTRAVEL business logic"
---

# Tasks: Sistema de Colas Asíncronas (RabbitMQ) y Caché Distribuida (Redis)

**Input**: Design documents from `/specs/014-rabbitmq-redis-infra/`

**Prerequisites**: `plan.md` (required), `spec.md` (required), `research.md`, `data-model.md`, `contracts/messaging-and-cache-contract.md`, `quickstart.md`

**Tests**: Integration and architecture tests are explicitly included to guarantee zero regression on existing 120 xUnit tests and verify Redis/RabbitMQ contracts.

**Organization**: Tasks are grouped by user story (`US1`–`US4`) so each increment can be implemented and validated independently without changing any business rule of `001`–`013`.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`, `US4`)
- All tasks include exact repository file paths

## Phase 1: Setup (Infrastructure, ADRs & Packages)

**Purpose**: Provision local Redis/RabbitMQ containers, NuGet packages (Infrastructure-only), configuration defaults, and ADRs (`ADR-018`, `ADR-019`).

- [x] T001 Record `ADR-018` (RabbitMQ + Transactional Outbox) and `ADR-019` (Redis Distributed Read Cache with `RP06` compliance) in docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md
- [x] T002 [P] Add `redis:7-alpine` and `rabbitmq:4-management-alpine` services with healthchecks and volumes in docker-compose.yml
- [x] T003 [P] Document `Caching__Provider`, `Redis__*`, `Messaging__Provider`, and `RabbitMq__*` environment variables in .env.example and default safe `Memory`/`InProcess` config sections in src/DMGoTravel.Api/appsettings.json
- [x] T004 Add `StackExchange.Redis` and `RabbitMQ.Client` (v7) NuGet packages strictly to src/DMGoTravel.Infrastructure/DMGoTravel.Infrastructure.csproj

---

## Phase 2: Foundational (Application Ports & Clean Architecture Guardrails)

**Purpose**: Define Clean Architecture ports and guardrails BEFORE wiring Redis or RabbitMQ adapters so `DMGoTravel.Domain` and `DMGoTravel.Application` stay 100% free of infrastructure dependencies.

**⚠️ CRITICAL**: No user story implementation begins until these ports and architecture tests are in place.

- [x] T005 [P] Create `IPublicReadCache` async DTO cache port in src/DMGoTravel.Application/Common/Interfaces/IPublicReadCache.cs
- [x] T006 [P] Extend `ICacheInvalidator` with `InvalidateHotels()` in src/DMGoTravel.Application/Common/Interfaces/ICacheInvalidator.cs
- [x] T007 [P] Create `IMessageBusPublisher` port in src/DMGoTravel.Application/Common/Interfaces/IMessageBusPublisher.cs
- [x] T008 [P] Create `IInfrastructureHealthProbe` port in src/DMGoTravel.Application/Common/Interfaces/IInfrastructureHealthProbe.cs
- [x] T009 Add architecture assertions ensuring `DMGoTravel.Domain` and `DMGoTravel.Application` have zero references to `StackExchange.Redis` and `RabbitMQ.Client` in tests/DMGoTravel.ArchitectureTests/CleanArchitectureTests.cs

**Checkpoint**: Ports and Clean Architecture guardrails verified; existing solution compiles cleanly.

---

## Phase 3: User Story 1 - Caché distribuida Redis con invalidación multi-instancia y fail-open (Priority: P1) 🎯 MVP

**Goal**: Serve descriptive public reads (`catalog`, `mobility`, `hotels` showcase) through Redis with epoch-based O(1) multi-instance invalidation after DB commit, strict `RP06` exclusion of availability/inventory, and transparent fail-open fallback to PostgreSQL/`IMemoryCache`.

**Independent Test**: Run `RedisCacheIntegrationTests` verifying cache hit/miss, instant invalidation on admin edit, fail-open when Redis is unreachable, and direct PostgreSQL read on reservation/inventory checks.

### Implementation for User Story 1

- [x] T010 [P] [US1] Create `RedisCacheOptions` configuration class in src/DMGoTravel.Infrastructure/Persistence/Caching/RedisCacheOptions.cs
- [x] T011 [P] [US1] Implement `MemoryPublicReadCache` fallback (`IMemoryCache`) and update `MemoryCacheInvalidator` with `InvalidateHotels()` in src/DMGoTravel.Infrastructure/Persistence/Caching/MemoryPublicReadCache.cs and src/DMGoTravel.Infrastructure/Persistence/Caching/CatalogCachingDecorators.cs
- [x] T012 [US1] Implement `RedisPublicReadCache` and `RedisCacheInvalidator` (O(1) epoch `INCR`, `AbortOnConnectFail = false`, 200ms timeout fail-open, structured logging) in src/DMGoTravel.Infrastructure/Persistence/Caching/RedisPublicReadCache.cs
- [x] T013 [US1] Integrate `IPublicReadCache` into descriptive public read queries (`ListCatalogQuery`, `ListPublicMobilityQuery`, `PublicHotelHandlers`) without touching availability or detail-booking queries in src/DMGoTravel.Application/Features/Catalog/ListCatalog/ListCatalogQuery.cs, src/DMGoTravel.Application/Features/Mobility/ListPublicMobility/ListPublicMobilityQuery.cs, and src/DMGoTravel.Application/Features/Hotels/Public/PublicHotelHandlers.cs
- [x] T014 [US1] Trigger post-commit `ICacheInvalidator.InvalidateHotels()` on hotel/room-type/image mutations in src/DMGoTravel.Application/Features/Hotels/Admin/AdminHotelHandlers.cs and src/DMGoTravel.Application/Features/Media/MediaHandlers.cs
- [x] T015 [US1] Wire switchable `Caching:Provider` (`Memory` | `Redis`) DI registration in src/DMGoTravel.Infrastructure/DependencyInjection.cs

### Tests for User Story 1

- [x] T016 [P] [US1] Add integration tests for Redis cache hit/miss, epoch invalidation on admin writes, fail-open fallback, and `RP06` availability bypass in tests/DMGoTravel.Api.IntegrationTests/RedisCacheIntegrationTests.cs

**Checkpoint**: User Story 1 fully functional and independently testable with Redis or Memory fallback.

---

## Phase 4: User Story 2 - Colas RabbitMQ + Outbox para Notificaciones Transaccionales (Priority: P1)

**Goal**: Relay committed PostgreSQL `NotificationDelivery` outbox entries to durable RabbitMQ topic exchange `dmgo.events` → `dmgo.notifications.dispatch` with retry TTL backoff, DLQ (`dmgo.notifications.dispatch.dlq`), and idempotent consumer dispatching via `ResendHttpEmailSender`.

**Independent Test**: Run `RabbitMqQueueIntegrationTests` for notification enqueue → RabbitMQ delivery within ≤2s, duplicate message redelivery producing 0 duplicate emails, and exhausted retries routing to DLQ + opening `NotificationIncident`.

### Implementation for User Story 2

- [x] T017 [P] [US2] Create `MessagingOptions`, `MessageEnvelope`, and `RabbitMqTopology` (`dmgo.events`, `dmgo.retry`, `dmgo.dlx`, primary/retry/DLQ queue declarations) in src/DMGoTravel.Infrastructure/Messaging/MessagingOptions.cs, src/DMGoTravel.Infrastructure/Messaging/MessageEnvelope.cs, and src/DMGoTravel.Infrastructure/Messaging/RabbitMqTopology.cs
- [x] T018 [P] [US2] Implement `RabbitMqConnectionProvider` (async v7 resilient connection + auto-recovery), `RabbitMqMessagePublisher` (publisher confirms + `DeliveryMode = Persistent`), and `NoOpMessageBusPublisher` in src/DMGoTravel.Infrastructure/Messaging/RabbitMqConnectionProvider.cs, src/DMGoTravel.Infrastructure/Messaging/RabbitMqMessagePublisher.cs, and src/DMGoTravel.Infrastructure/Messaging/NoOpMessageBusPublisher.cs
- [x] T019 [US2] Add additive EF Core migration `AddOutboxQueuedTimestamps` (nullable `QueuedAtUtc` on `NotificationDelivery` and `PendingAuditEntry` for relay coordination without altering business columns) in src/DMGoTravel.Infrastructure/Persistence/Migrations/
- [x] T020 [US2] Add single-delivery idempotent dispatch command `DispatchNotificationByIdCommand` (reusing existing `IEmailSender` and `NotificationIncident` logic) in src/DMGoTravel.Application/Features/Notifications/NotificationHandlers.cs
- [x] T021 [US2] Implement `OutboxRelayWorker` (`BackgroundService` relaying pending PostgreSQL outbox records to RabbitMQ with reconciliation after broker downtime) in src/DMGoTravel.Infrastructure/Messaging/OutboxRelayWorker.cs
- [x] T022 [US2] Implement `RabbitMqNotificationConsumer` (`BasicQos`, idempotent PostgreSQL status check, retry backoff routing, DLQ on poison/exhausted messages) in src/DMGoTravel.Infrastructure/Messaging/RabbitMqNotificationConsumer.cs

---

## Phase 5: User Story 3 - Colas RabbitMQ para Auditoría Post-Cobro y Vencimientos (Priority: P2)

**Goal**: Route `PendingAuditEntry` recovery (`010`) and `Reservation` expiry checks (`003`) through dedicated durable RabbitMQ queues (`dmgo.audit.recovery`, `dmgo.reservations.expiry`) with idempotent consumers, retry queues, and DLQs preserving ≤60s expiry SLA and zero double releases.

**Independent Test**: Run `RabbitMqQueueIntegrationTests` verifying pending audit recovery via RabbitMQ, concurrent expiry consumer single hold release ≤60s, and malformed message routing to DLQ.

### Implementation for User Story 3

- [x] T023 [P] [US3] Implement `RabbitMqPendingAuditConsumer` executing `RecoverPendingAuditCommand` with retry backoff and DLQ escalation in src/DMGoTravel.Infrastructure/Messaging/RabbitMqPendingAuditConsumer.cs
- [x] T024 [P] [US3] Implement `RabbitMqReservationExpiryConsumer` executing `ProcessExpiredReservationsCommand` idempotently with concurrency protection in src/DMGoTravel.Infrastructure/Messaging/RabbitMqReservationExpiryConsumer.cs
- [x] T025 [US3] Update `ReservationExpiryWorker` to publish `reservation.expiry.check` trigger messages when `Messaging:Provider == "RabbitMq"` (or execute directly in `InProcess` mode) in src/DMGoTravel.Infrastructure/Services/ReservationExpiryWorker.cs
- [x] T026 [US3] Wire switchable `Messaging:Provider` (`InProcess` | `RabbitMq`) DI registration (hosted consumers + `OutboxRelayWorker` in RabbitMQ mode vs existing `NotificationDispatchWorker` + `PendingAuditRecoveryWorker` in `InProcess` mode) in src/DMGoTravel.Infrastructure/DependencyInjection.cs

### Tests for User Story 3

- [x] T027 [P] [US3] Add integration tests for RabbitMQ outbox relay, idempotent duplicate delivery, retry-to-DLQ routing, pending audit recovery, and concurrent expiry consumers in tests/DMGoTravel.Api.IntegrationTests/RabbitMqQueueIntegrationTests.cs

**Checkpoint**: User Stories 2 & 3 fully operational via RabbitMQ with guaranteed `InProcess` fallback.

---

## Phase 6: User Story 4 - Observabilidad, Health Checks y Regresión Cero (Priority: P1)

**Goal**: Expose additive dependency health visibility on `GET /health`, verify zero regressions across all 120 existing xUnit tests, Vitest, Playwright, and k6 benchmarks, and validate quickstart procedures.

**Independent Test**: Run full offline regression suite + full Redis/RabbitMQ Docker Compose smoke validation from `quickstart.md`.

- [x] T028 [US4] Implement `InfrastructureHealthProbe` checking PostgreSQL, Redis (fail-open Degraded), and RabbitMQ connection state in src/DMGoTravel.Infrastructure/Services/InfrastructureHealthProbe.cs
- [x] T029 [US4] Enrich `GET /health` backward-compatibly with `dependencies` status (`Healthy`/`Degraded`/`Unhealthy`) in src/DMGoTravel.Api/Program.cs
- [x] T030 [US4] Execute full regression verification: `dotnet build`, all 120 existing xUnit tests (`Domain`, `Architecture`, `Api.IntegrationTests`), new Redis/RabbitMQ integration suites, `frontend-peru-premium` typecheck/Vitest, and `quickstart.md` fail-open & DLQ checks
- [x] T031 [P] [US4] Update CI workflow (optional Redis/RabbitMQ service containers or separate infra job) in .github/workflows/ci.yml

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)** → **Phase 2 (Foundational Ports)** — BLOCKS all user stories.
- **Phase 3 (US1 - Redis)** and **Phase 4 (US2 - RabbitMQ Notifications)** can proceed in parallel after Phase 2.
- **Phase 5 (US3 - RabbitMQ Audit & Expiry)** depends on Phase 4 RabbitMQ connection/topology foundation (`T017`, `T018`).
- **Phase 6 (US4 - Health & Full Regression)** depends on US1, US2, and US3 completion.

### Parallel Opportunities

- `T001`, `T002`, `T003` can run in parallel during Setup.
- `T005`, `T006`, `T007`, `T008` (all Application ports) can run in parallel.
- `T010`, `T011` (Redis/Memory options & fallback) and `T017`, `T018` (RabbitMQ options/topology/connection) can run in parallel across US1 and US2.
- `T023`, `T024` (Audit & Expiry AMQP consumers) can run in parallel.

---

## Implementation Strategy

### MVP First (Increment 1: Redis + Outbox Notifications)

1. Complete Phase 1 (Setup + ADRs + Docker Compose) and Phase 2 (Ports + ArchitectureTests).
2. Complete Phase 3 (US1 — Redis distributed read cache with fail-open & O(1) epoch invalidation) → validate independently.
3. Complete Phase 4 (US2 — RabbitMQ Outbox relay + Notification consumer + DLQ) → validate independently.
4. Complete Phase 5 (US3 — Audit recovery & Reservation expiry queues) and Phase 6 (US4 — Health probe + full 120-test regression).

---

## Notes

- Zero changes to `DMGoTravel.Domain` business entities or `/api/v1` OpenAPI contracts (`001`–`013`).
- Default configuration (`Caching:Provider = "Memory"`, `Messaging:Provider = "InProcess"`) guarantees all existing tests run without requiring Docker Redis/RabbitMQ unless opted in.
- Execute `/speckit-implement` when ready to implement tasks `T001`–`T031`.
