<!--
Sync Impact Report
- Version change: 1.1.0 -> 1.2.0 (MINOR: replaces the target cloud topology Vercel/Render/Supabase/Cloudflare with AWS sa-east-1 per ADR-020; all 7 NON-NEGOTIABLE core principles preserved unchanged)
- Modified principles:
  - None (principles I-VII unchanged; Redis/RabbitMQ remain authorized but run as evolutionary components, v1 AWS uses Memory/InProcess providers)
- Modified sections:
  - Technical & Operational Constraints: Persistence (Supabase -> Amazon RDS PostgreSQL 16), External Integrations (Cloudflare R2 -> Amazon S3 via S3MediaStorage), Target Cloud Topology (AWS), Secrets Management (AWS Secrets Manager + GitHub OIDC), new Deployment & Delivery constraint
- Templates requiring updates:
  - .specify/templates/*.md: ✅ aligned (no principle changes)
- Follow-up TODOs:
  - ADR-020 recorded in docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md (done 2026-12-10)
  - Implement specs/015-aws-deployment

Previous report (1.0.0 -> 1.1.0):
- Version change: 1.0.0 -> 1.1.0 (MINOR: authorizes Redis distributed cache and RabbitMQ message broker as infrastructure capabilities within the Modular Monolith while preserving all 7 NON-NEGOTIABLE core principles)
- Modified principles:
  - III. Transactional Concurrency & Zero Overselling (expanded caching rule from IMemoryCache-only to Redis distributed cache + local fallback strictly for descriptive public reads, preserving RP06)
  - VI. Decoupled Reliability & Outbox Delivery (expanded asynchronous dispatch to allow RabbitMQ message broker + Dead-Letter Queues backed by PostgreSQL Transactional Outbox with InProcess fallback)
- Added sections:
  - None (expanded Technical & Operational Constraints with Redis & RabbitMQ operational rules and ADR-018/ADR-019 requirement)
- Removed sections:
  - Removed V1 blanket prohibition of Redis and RabbitMQ from Technical & Operational Constraints (Kafka, Kubernetes, microservices, and separate API Gateway remain excluded without a new ADR)
- Templates requiring updates:
  - .specify/templates/plan-template.md: ✅ aligned
  - .specify/templates/spec-template.md: ✅ aligned
  - .specify/templates/tasks-template.md: ✅ aligned
  - .specify/templates/checklist-template.md: ✅ aligned
- Follow-up TODOs:
  - Record ADR-018 (RabbitMQ + Transactional Outbox) and ADR-019 (Redis Distributed Cache) in docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md during 014-rabbitmq-redis-infra implementation
-->

# DMGOTRAVEL Constitution

## Core Principles

### I. Modular Monolith & Clean Architecture (NON-NEGOTIABLE)

DMGOTRAVEL backend MUST remain a single deployable ASP.NET Core 10 Modular Monolith organized
strictly under Clean Architecture with four projects: `DMGoTravel.Domain`, `DMGoTravel.Application`,
`DMGoTravel.Infrastructure`, and `DMGoTravel.Api`.

- `DMGoTravel.Domain` MUST have zero dependencies on ASP.NET Core, Entity Framework Core,
  PostgreSQL, Redis, RabbitMQ, or external provider SDKs (enforced by `DMGoTravel.ArchitectureTests`).
- `DMGoTravel.Application` MUST organize use cases via CQRS (`MediatR` Commands/Queries +
  `FluentValidation`) and depend solely on `DMGoTravel.Domain` and explicit port interfaces
  (including cache and messaging abstractions).
- `DMGoTravel.Infrastructure` MUST implement persistence (`EF Core 10` + `Npgsql`), caching
  providers/decorators (Redis with local fallback), message broker adapters/consumers (RabbitMQ
  with `InProcess` fallback), hosted background workers, and external adapters behind Application ports.
- `DMGoTravel.Api` MUST expose REST/HTTPS/JSON Minimal API endpoints under `/api/v1`,
  documented with OpenAPI 3.1 (`/openapi/v1.yaml`, `/swagger`) and uniform RFC 7807
  `ProblemDetails` errors.
- Modules (`Identity`, `Catalog`, `Hotels`, `Reservations`, `Payments`, `Notifications`,
  `Reports`, `Audit`, `Exports`, `Mobility`) MUST communicate through in-process Application
  contracts, local PostgreSQL transactions, or brokered asynchronous outbox events — never by
  splitting the monolith into microservices or adding a separate API Gateway without a formal ADR.

**Rationale**: Delivers clear functional boundaries, maintainability (`AC06`), and atomic local
transactions while allowing horizontal scalability through Redis and RabbitMQ (`ADR-001`, `ADR-002`).

### II. Backend Financial Authority & Historical Integrity (NON-NEGOTIABLE)

All monetary calculations MUST execute exclusively on the backend in Peruvian Soles (`PEN`)
with two decimal places (`Money` value object), ignoring any client-supplied prices or totals.

- Reservations MUST persist immutable historical snapshots (`ReservationOfferSnapshot` and
  `ReservationLodgingSnapshot`) of offer names, prices, departure windows, hotel/room details,
  and assigned schedules at creation time (`RN-02`, `RN-03`, `RP03`, `DEC-004`).
- Subsequent edits to catalog prices, discounts, hotel rates, schedules, or logical
  deactivation of offers, departures, hotels, room types, or lodging proposals MUST NOT alter
  or cancel existing reservations (`DEC-007`, `DEC-026`, `DEC-032`).
- Lodging pricing MUST be calculated as `BaseRate × integer multiples of 24-hour periods` for
  a single room per reservation, independent of traveler count (`DEC-006`, `DEC-008`, `DEC-018`).

**Rationale**: Prevents client-side price tampering (`RS06`) and guarantees financial auditability
over time.

### III. Transactional Concurrency & Zero Overselling (NON-NEGOTIABLE)

Every availability-critical operation (tourist departure seats and hotel room-night inventory)
MUST execute inside an atomic PostgreSQL transaction (`IUnitOfWork`) protected by explicit
concurrency control (`RowVersion` optimistic concurrency and DB constraints) (`RN-07`, `RN-12`,
`RN-13`, `RP02`, `AC07`).

- Composite reservations (`tour/package + optional lodging`) MUST validate and hold both tourist
  seats (`TourDeparture`) and room nights (`RoomInventoryNight`) atomically; any failure MUST
  roll back all holds with zero partial reservations persisted (`RN-12`, `RN-13`).
- Administrative capacity or inventory reductions below active committed reservations and
  pending holds MUST be rejected (`DEC-025`).
- Caching (`Redis` distributed cache with `IMemoryCache` fallback via Decorator/Cache port) MUST
  be restricted strictly to descriptive public reads (public catalog, public mobility, public
  hotel showcase) with explicit multi-instance invalidation on admin mutations, and MUST NEVER
  be the source of truth for booking availability, seat/room inventory, reservation state,
  payments, or audit (`RP06`).
- Cache outages MUST fail open transparently to PostgreSQL without failing HTTP requests (`AC02`).

**Rationale**: Guarantees zero overselling, zero negative inventory, and low-latency multi-instance
read scalability (`AC01`, `AC03`, `AC07`).

### IV. Payment-Verified Lifecycle & Idempotency (NON-NEGOTIABLE)

A reservation starts in `pending` and MUST transition `pending → confirmed` ONLY after
automated backend validation of an official Culqi payment confirmation (cards or Yape;
`RN-14`, `DEC-002`, `DEC-012`). Administrative users MUST NOT manually confirm unpaid
reservations.

- Payment windows MUST enforce exclusive cutoffs per reservation: strictly before 15 minutes
  to initiate payment, plus up to 5 minutes of validation tolerance (strictly before 20
  minutes total) exclusively for an in-flight payment started on time (`DEC-020`, `DEC-028`,
  `DEC-029`).
- Expired `pending` reservations MUST transition automatically to `cancelled` (never an
  `expired` status) and release holds exactly once within 60 seconds (`RF21`, `RF22`,
  `DEC-034`).
- Late, duplicate, or amount/currency-observed payments MUST NOT confirm or reactivate a
  cancelled reservation; they MUST open a traceable `RefundCase` requiring explicit admin
  authorization prior to Culqi execution (`DEC-001`, `DEC-017`, `DEC-120`, `DEC-124`, `DEC-126`).
- All mutating commands with `Idempotency-Key`, payment/email webhooks (`ProcessedWebhookEvent`),
  message broker consumers (under RabbitMQ at-least-once delivery), cancellations, expirations,
  and notifications MUST be idempotent (`RN-15`, `RN-16`, `RN-22`, `RS09`).
- `completed` is strictly terminal (`RN-23`); `cancelled` has no automatic reopening.

**Rationale**: Eliminates double charges, duplicate broker deliveries, race conditions between
cancellation and payment (`DEC-033`), and inconsistent financial states.

### V. Security, Resource Isolation & Append-Only Audit (NON-NEGOTIABLE)

The platform MUST enforce defense-in-depth authentication, authorization, privacy, and
tamper-evident auditing (`AC04`, `AC05`, `AC09`, `RS01`–`RS12`).

- Authentication MUST use PBKDF2 password hashing, short-lived RS256 JWT access tokens (5 min),
  persisted rotating refresh tokens with reuse detection, and Google OAuth 2.0 / OIDC
  with PKCE (`S256`).
- Authorization MUST enforce RBAC (`client`, `admin`) with zero public admin registration
  (`RN-26`, `RN-27`, `RS03`, `RS04`). Clients MUST access only their own private resources;
  foreign resource requests MUST return `404 Not Found` without leaking existence or data
  (`RN-25`, `RS05`, `DEC-014`, `DEC-022`).
- Sensitive card data MUST NEVER be stored in DMGOTRAVEL (`RN-18`, `RS07`) and MUST NEVER be
  placed inside Redis cache entries or RabbitMQ message payloads. External webhooks MUST
  validate signatures (Culqi HMAC-SHA256, Resend Svix; `RS08`). Uploaded images MUST pass
  magic-byte validation (`JPG`/`PNG`/`WebP`, `≤ 5 MB`; `RS10`, `DEC-048`, `DEC-083`).
- Entities with historical dependencies (users, offers, hotels, room types) MUST use logical
  deletion (`RN-30`, `RP04`). Logical account closure MUST preserve reservations, payments, and
  audit records while revoking reusable tokens and anonymizing administrative PII views.
- Critical mutations MUST write append-only `AuditLog` entries (`actor`, `action`, `entity`,
  `entityId`, `occurredAtUtc`, sanitized `changesJson` without secrets/PII; `RN-28`, `RN-29`).
  Controllable mutations fail closed when audit persistence fails; post-payment irreversible
  facts fall back to `PendingAuditEntry` recovery (`DEC-162`, `DEC-163`).

**Rationale**: Protects customer privacy, prevents privilege escalation, keeps broker/cache
payloads free of sensitive secrets, and preserves non-repudiable operational traceability.

### VI. Decoupled Reliability & Outbox Delivery

External service failures (Resend email outages, temporary audit persistence faults after an
already-confirmed charge, transient RabbitMQ or Redis unavailability) MUST NOT roll back a
confirmed payment or block independent platform capabilities (`AC02`, `ADR-008`).

- Asynchronous workloads (transactional email dispatch, pending post-payment audit recovery,
  and background expiration triggers) MUST persist their authoritative intent in PostgreSQL
  first (Transactional Outbox: `NotificationDelivery`, `PendingAuditEntry`, `Reservation`),
  then relay to RabbitMQ topic exchanges with retry queues and Dead-Letter Queues (`DLQ`),
  retaining an automatic `InProcess` fallback when RabbitMQ is disabled or temporarily unavailable.
- Dates MUST be persisted in UTC (`RP08`) and interpreted/presented in Peru local time
  (`America/Lima`, UTC-5) where business rules specify local schedules (`DEC-023`).

**Rationale**: Combines near-real-time decoupled processing and horizontal worker scalability
with zero message loss and resilient graceful degradation.

### VII. Testability & Spec-Driven Traceability

Every feature specification in `specs/` MUST trace explicitly to the project's canonical
requirements (`HU-01`–`HU-23`, `RF01`–`RF24`, `RN-01`–`RN-30`, `AC01`–`AC12`, `DEC-001`–`DEC-241`,
and subsequent ADRs) and MUST remain verifiable through automated tests runnable without live
paid provider credentials (`AC11`).

- Backend verification MUST cover Domain unit tests (`DMGoTravel.Domain.Tests`), Clean
  Architecture dependency tests (`DMGoTravel.ArchitectureTests`), and real PostgreSQL 16 HTTP
  integration tests (`DMGoTravel.Api.IntegrationTests`), keeping all existing tests runnable
  without requiring live Redis/RabbitMQ unless executing dedicated broker/cache integration suites.
- Frontend verification (`frontend-peru-premium/`) MUST cover TypeScript typechecking, Vitest
  component/service tests, and Playwright E2E/accessibility suites.
- Performance and concurrency targets (`AC01`, `AC07`) MUST remain verifiable via k6 load
  scripts in `tests/k6/`.

**Rationale**: Keeps specifications synchronized with the actual implemented system and prevents
regressions across sprints.

## Technical & Operational Constraints

- **Backend Runtime & Stack**: .NET 10 (`net10.0`), C#, ASP.NET Core Minimal API, MediatR 14.3,
  FluentValidation 12.2, Entity Framework Core 10 + Npgsql 10 (`RC03`–`RC10`).
- **Frontend Runtime & Stack**: React 19, TypeScript 5.8, Vite 6, React Router 7, Tailwind CSS 4
  in `frontend-peru-premium/`, consuming `/api/v1` exclusively over HTTPS/JSON (`RC01`, `RC02`,
  `RC06`, `RP07`).
- **Persistence & Migrations**: PostgreSQL 16 (Amazon RDS in private subnets, encrypted with KMS,
  `SSL Mode=Require`, per `ADR-020`), versioned EF Core
  migrations in `src/DMGoTravel.Infrastructure/Persistence/Migrations/` (`RC09`–`RC11`,
  `RP01`–`RP08`). Data Protection keys persist to PostgreSQL outside Development.
- **Distributed Caching (Authorized by Constitution v1.1.0 / `ADR-019`)**: Redis 7+
  (`StackExchange.Redis` / `IDistributedCache`) for descriptive public catalog, mobility, and
  public hotel showcase reads with explicit multi-instance invalidation and automatic fail-open
  fallback to `IMemoryCache` / PostgreSQL. Strict `RP06` compliance: never caches availability,
  inventory, reservations, payments, or secrets.
- **Asynchronous Messaging & Queues (Authorized by Constitution v1.1.0 / `ADR-018`)**: RabbitMQ
  4+ (`RabbitMQ.Client`) operating strictly as an asynchronous transport downstream of the
  PostgreSQL Transactional Outbox (`NotificationDelivery`, `PendingAuditEntry`, expiry triggers),
  with durable queues, retry backoff, Dead-Letter Queues (`DLQ`), idempotent consumers, and
  `InProcess` `BackgroundService` fallback when broker mode is disabled.
- **Identity Strategy**: Dedicated in-monolith `Identity` domain and infrastructure module
  (PBKDF2 + RS256 JWT + rotating refresh tokens + Google OAuth 2.0 PKCE `S256`) fulfilling
  `RC12`–`RC13` with stateless SPA authentication.
- **External Integrations**: Culqi HTTP gateway (cards/Yape + refunds + HMAC webhooks), Resend
  HTTP email sender (Svix webhooks), Google OAuth 2.0 / OIDC PKCE, and `IMediaStorage`
  (`LocalSandboxMediaStorage` locally; `S3MediaStorage` over a private Amazon S3 bucket with IAM
  instance-role credentials in AWS, per `ADR-020`).
- **Target Cloud Topology (`ADR-020`)**: AWS `us-east-2` (regional, por SCP organizacional; portable vía `var.aws_region`) + `us-east-1` (CloudFront/WAF/ACM global). Route 53 → CloudFront + AWS WAF →
  (a) private S3 frontend bucket via OAC and (b) `/api/*` + `/health` to an HTTPS Application Load
  Balancer → a single EC2 instance running the monolith Docker container on port 8080 → RDS
  PostgreSQL 16 (private), S3 media (private), Secrets Manager, CloudWatch. Redis and RabbitMQ are
  evolutionary components (v1: `Caching:Provider=Memory`, `Messaging:Provider=InProcess`). No
  microservices, Kafka, Kubernetes/ECS/EKS, or separate API Gateway without a formal ADR.
- **Deployment & Delivery (`ADR-020`)**: GitHub Actions authenticates to AWS exclusively via OIDC;
  images are pushed to Amazon ECR tagged with the immutable commit SHA and rolled out to EC2 via AWS
  Systems Manager Run Command (no public SSH). Infrastructure is defined as code in `infra/terraform/`.
- **Secrets Management**: Zero real secrets in version control, Docker images, or GitHub variables
  (`RS02`); in AWS, runtime secrets live in AWS Secrets Manager and are injected as environment
  variables at container start; locally, environment variables and
  `appsettings.Local.json` (ignored) supply credentials, with mandatory startup guards for
  webhook secrets outside Development.

## Development Workflow & Quality Gates

1. **Spec Kit Lifecycle**: All new or amended features follow
   `/speckit-constitution` → `/speckit-specify` → `/speckit-clarify` → `/speckit-plan` →
   `/speckit-tasks` → `/speckit-analyze` → `/speckit-implement` → `/speckit-converge`.
2. **Baseline Preservation**: Existing implemented features `001`–`013` under `specs/` serve as
   the canonical Spec Kit baseline synchronized with the current codebase. New features continue
   sequential numbering starting at `014`.
3. **Mandatory Quality Gates before Release/Merge**:
   - `dotnet build DMGoTravel.slnx` compiles with 0 errors.
   - `DMGoTravel.ArchitectureTests`, `DMGoTravel.Domain.Tests`, and
     `DMGoTravel.Api.IntegrationTests` pass against PostgreSQL 16 (CI in
     `.github/workflows/ci.yml`).
   - `frontend-peru-premium` passes `npm run typecheck`, `npm test`, and `npm run build`.
   - OpenAPI 3.1 contract (`sdd/diseno/openapi/dmgo-api-v1.yaml` served at `/openapi/v1.yaml`)
     remains synchronized with implemented Minimal API routes and `ProblemDetails` responses.
4. **Architectural Change Discipline**: Any change affecting core constraints (database engine,
   payment provider, modular monolith boundary, API Gateway introduction, auth strategy,
   messaging broker, distributed cache, or cloud hosting topology) MUST record a new ADR in
   `docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md` and amend this constitution
   before implementation.

## Governance

- This constitution supersedes ad-hoc practices and unratified design drafts for all Spec Kit
  workflows in this repository.
- Amendments MUST follow Semantic Versioning:
  - **MAJOR**: Removal or incompatible redefinition of a NON-NEGOTIABLE principle or constraint.
  - **MINOR**: Addition of a new principle, section, or materially expanded governance rule.
  - **PATCH**: Clarifications, wording improvements, or non-semantic refinements.
- Every `plan.md` MUST pass a Constitution Check against Principles I–VII; any deviation MUST
  be explicitly justified in the plan's Complexity Tracking table.
- Runtime development guidance and active feature pointers are maintained in `AGENTS.md`,
  `specs/README.md`, and `.specify/feature.json`.

**Version**: 1.2.0 | **Ratified**: 2026-10-19 | **Last Amended**: 2026-12-10
