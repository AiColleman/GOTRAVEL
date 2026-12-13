# Implementation Plan: Consulta y Operación Administrativa de Reservas

**Branch**: `009-administracion-reservas` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/009-administracion-reservas/spec.md`

## Summary

Implements `admin`-only paginated reservation querying with AND-combined filters, full operational detail views, and strictly bounded `confirmed → completed` and `confirmed → cancelled` transitions with atomic resource release, automatic `RefundCase` creation, outbox customer notification, `If-Match`/`Idempotency-Key` guards, and fail-closed audit logging across ASP.NET Core 10 and `frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx`.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql

**Storage**: PostgreSQL 16 (`reservations`, `reservation_holds`, `refund_cases`, `notification_deliveries`, `audit_logs`)

**Testing**: xUnit v3 (`AdminReservationDomainTests`, `AdminReservationTests`), Playwright (`admin-full-console.spec.ts`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `sa-east-1`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + Admin Console UI)

**Performance Goals**: Indexed paginated admin queries and single-transaction transitions with `RowVersion` concurrency protection

**Constraints**: Strict `admin` RBAC (`IAdminAccessGuard`), zero manual `pending → confirmed`, `If-Match` & `Idempotency-Key`, Peru-time cutoff checks using historical snapshots

**Scale/Scope**: Covers `HU-16`, `HU-17`, `RF14` across 4 endpoints in `AdminReservationEndpoints.cs`, 4 CQRS handlers, and admin console view

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — Domain rules live in `Reservation.cs`; admin queries use dedicated `IAdminReservationRepository`.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Start/end cutoffs evaluate immutable `OfferSnapshot`/`LodgingSnapshot`; no historical fields editable.
- **III. Transactional Concurrency & Zero Overselling**: PASS — Cancel transition + hold release + `RefundCase` + `AuditLog` commit atomically inside `IUnitOfWork`.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — No manual `pending` confirmation/cancellation; `Idempotency-Key` and `If-Match` prevent stale or duplicate transitions.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Enforces `admin` role, fail-closed `AuditLog`, zero card details exposed.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Customer cancellation email dispatched via `NotificationDelivery` outbox.
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified in `AdminReservationDomainTests`, `AdminReservationTests`, and `admin-full-console.spec.ts`.

## Project Structure

### Documentation (this feature)

```text
specs/009-administracion-reservas/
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
├── DMGoTravel.Domain/Modules/Reservations/Reservation.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/IAdminReservationRepository.cs
│   └── Features/AdminReservations/
│       ├── CancelAdminReservation/CancelAdminReservationCommand.cs
│       ├── CompleteAdminReservation/CompleteAdminReservationCommand.cs
│       ├── Dtos/AdminReservationDtos.cs
│       ├── GetAdminReservation/GetAdminReservationQuery.cs
│       └── ListAdminReservations/ListAdminReservationsQuery.cs
├── DMGoTravel.Infrastructure/Persistence/Repositories/
│   └── AdminReservationRepository.cs
└── DMGoTravel.Api/Endpoints/AdminReservationEndpoints.cs

frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx

tests/
├── DMGoTravel.Domain.Tests/AdminReservationDomainTests.cs
└── DMGoTravel.Api.IntegrationTests/AdminReservationTests.cs
```

**Structure Decision**: Segregating admin read/write operations into `Features/AdminReservations/` and `AdminReservationRepository` keeps client isolation (`001-reservas`) strictly decoupled from administrative operations.

## Complexity Tracking

No constitution violations.
