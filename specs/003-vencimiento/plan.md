# Implementation Plan: Vencimiento Automático y Liberación de Disponibilidad

**Branch**: `003-vencimiento` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/003-vencimiento/spec.md`

## Summary

Implements automated expiration of `pending` reservations and idempotent release of tourist seats and hotel room nights via a dedicated Application command (`ProcessExpiredReservationsCommand`) executed periodically by an in-process ASP.NET Core hosted worker (`ReservationExpiryWorker`, polling interval clamped 5–60 seconds, default 30s) inside PostgreSQL atomic transactions, recording `reservation.auto_cancelled` audit events and honoring the ≤60-second SLA.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`)

**Primary Dependencies**: ASP.NET Core `BackgroundService` (`IHostedService`), MediatR 14.3, EF Core 10 + Npgsql 10

**Storage**: PostgreSQL 16 (`reservations`, `reservation_holds`, `tour_departures`, `room_inventory_nights`, `audit_logs`)

**Testing**: xUnit v3 (`ReservationExpiryDomainTests`, `ReservationExpiryTests`)

**Target Platform**: Linux Docker container (Amazon EC2, `sa-east-1`, `ADR-020`)

**Project Type**: Backend Modular Monolith hosted background worker + CQRS command

**Performance Goals**: Cutoff-to-commit ≤60 seconds (`DEC-034`, verified by `ReservationExpiryTests.Expiry_Worker_ShouldCommitWithin60Seconds`)

**Constraints**: Idempotent execution (`RN-22`), single hold release, atomic DB transaction, strict isolation from HTTP request threads (`AC02`)

**Scale/Scope**: Covers `HU-20`, `RF21`, `RF22` via 1 Application command, 1 `BackgroundService`, and domain/integration test suites

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `ReservationExpiryWorker` delegates all business rules to `ProcessExpiredReservationsCommand` via `IMediator`.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Snapshots and historical totals remain untouched upon auto-cancellation.
- **III. Transactional Concurrency & Zero Overselling**: PASS — Atomic release of `TourDeparture` and `RoomInventoryNight` inside `IUnitOfWork` with `RowVersion`.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Evaluates exact exclusive 15m/20m deadlines; never mutates `confirmed`/`completed`/`cancelled`.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Writes `reservation.auto_cancelled` with `actorType: "system"` to `AuditLog`.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Worker runs isolated from HTTP pipeline and catches/retries errors per cycle.
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified in `ReservationExpiryDomainTests` and `ReservationExpiryTests`.

## Project Structure

### Documentation (this feature)

```text
specs/003-vencimiento/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── worker-contract.md
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
src/
├── DMGoTravel.Domain/Modules/Reservations/
│   ├── CancellationOrigin.cs
│   ├── Reservation.cs
│   └── ReservationHold.cs
├── DMGoTravel.Application/Features/Reservations/
│   └── ExpireReservations/ProcessExpiredReservationsCommand.cs
└── DMGoTravel.Infrastructure/Services/
    └── ReservationExpiryWorker.cs

tests/
├── DMGoTravel.Domain.Tests/ReservationExpiryDomainTests.cs
└── DMGoTravel.Api.IntegrationTests/ReservationExpiryTests.cs
```

**Structure Decision**: Keep expiration rules inside `DMGoTravel.Domain`/`Application` (`ProcessExpiredReservationsCommand`) and isolate scheduling mechanics inside `DMGoTravel.Infrastructure/Services/ReservationExpiryWorker.cs`.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|---|---|---|
| `BackgroundService` (`ReservationExpiryWorker`) instead of Hangfire (`RC17` initial doc) | Lightweight, zero external scheduler schema/license overhead in ASP.NET Core 10 Modular Monolith while maintaining PostgreSQL persistence, idempotency, and verified ≤60s SLA (`README.md` & Constitution Technical Constraints) | Adding Hangfire in V1 introduces extra tables, dashboard auth surface, and licensing overhead unnecessary when PostgreSQL holds the authoritative deadlines and `IHostedService` polls safely every 30s |
