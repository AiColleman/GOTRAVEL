# Implementation Plan: Notificaciones y Comprobantes por Correo (Resend)

**Branch**: `004-notificaciones` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/004-notificaciones/spec.md`

## Summary

Implements asynchronous transactional email delivery using the PostgreSQL Transactional Outbox pattern (`NotificationDelivery` + `NotificationDispatchWorker`), `ResendHttpEmailSender` over `IHttpClientFactory`, Svix-verified Resend webhook ingestion (`POST /api/v1/webhooks/resend`), masked `NotificationIncident` tracking, and admin incident/resend management endpoints (`/api/v1/admin/notification-incidents`, `/api/v1/admin/notification-deliveries/{id}/resend`).

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, `BackgroundService`, MediatR 14.3, EF Core 10 + Npgsql, `IHttpClientFactory` (`Resend`, 15s timeout), `HmacWebhookSignatureVerifier` (Svix)

**Storage**: PostgreSQL 16 (`notification_deliveries`, `notification_incidents`, `processed_webhook_events`, `audit_logs`)

**Testing**: xUnit v3 (`Phase6DomainTests`, `Phase6IntegrationsTests`, `AdminReportsAndAuditRecoveryTests`), Playwright (`admin-full-console.spec.ts`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `sa-east-1`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith Outbox Worker + REST API + Admin Console UI)

**Performance Goals**: Non-blocking enqueue inside business transactions; decoupled background dispatch with exponential/scheduled retries (`AC02`)

**Constraints**: Mandatory `Resend:WebhookSecret` outside Development (`Program.cs`), masked recipient emails in incidents (`AC05`), zero secrets/card data in emails or logs (`RN-18`)

**Scale/Scope**: Covers `HU-09`, `RF09`, and `004-C` across 4 HTTP endpoints (1 Resend webhook + 3 admin endpoints), 2 domain entities, 1 background worker, and admin UI panel

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `IEmailSender` isolates `ResendHttpEmailSender` in Infrastructure.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Receipts read persisted historical reservation amounts.
- **III. Transactional Concurrency & Zero Overselling**: PASS — Outbox records commit atomically with business state transitions.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Resend webhooks deduplicated via `ProcessedWebhookEvent`; manual resend guarded by `Idempotency-Key`.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Svix signature verification, `admin`-only incident access, masked emails (`bo***@example.test`), audited resends.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — `NotificationDispatchWorker` retries independently; Resend outages never roll back payments.
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified without live Resend credentials in `Phase6IntegrationsTests` and `Phase6DomainTests`.

## Project Structure

### Documentation (this feature)

```text
specs/004-notificaciones/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── api-contract.md
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
src/
├── DMGoTravel.Domain/Modules/Notifications/
│   ├── NotificationDelivery.cs
│   └── NotificationIncident.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/
│   │   ├── IDevEmailTokenStore.cs
│   │   └── INotificationRepository.cs
│   └── Features/
│       ├── Notifications/
│       │   ├── NotificationDtos.cs
│       │   ├── NotificationHandlers.cs
│       │   └── ReservationEmailNotifier.cs
│       └── Webhooks/ProcessResendWebhookCommand.cs
├── DMGoTravel.Infrastructure/
│   ├── Integrations/
│   │   ├── HmacWebhookSignatureVerifier.cs
│   │   ├── ResendHttpEmailSender.cs
│   │   └── SimulatedIntegrations.cs
│   ├── Persistence/
│   │   ├── Configurations/NotificationConfiguration.cs
│   │   └── Repositories/NotificationRepository.cs
│   └── Services/
│       ├── DevEmailTokenStore.cs
│       └── NotificationDispatchWorker.cs
└── DMGoTravel.Api/Endpoints/
    ├── AdminNotificationEndpoints.cs
    └── WebhookEndpoints.cs

frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx

tests/
├── DMGoTravel.Domain.Tests/Phase6DomainTests.cs
└── DMGoTravel.Api.IntegrationTests/Phase6IntegrationsTests.cs
```

**Structure Decision**: Transactional Outbox in PostgreSQL paired with `NotificationDispatchWorker` cleanly decouples business commits from Resend network latency and failures.

## Complexity Tracking

No constitution violations. Outbox polling uses ASP.NET Core `BackgroundService` aligned with Constitution Technical Constraints.
