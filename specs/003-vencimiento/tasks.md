---
description: "Task list for implemented feature 003-vencimiento"
---

# Tasks: Vencimiento Automático y Liberación de Disponibilidad

**Input**: Design documents from `/specs/003-vencimiento/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/worker-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Implement exclusive 15/20-minute expiration predicates and auto-cancellation transition in src/DMGoTravel.Domain/Modules/Reservations/Reservation.cs
- [x] T002 [P] Implement idempotent single-release `ReservationHold` transitions in src/DMGoTravel.Domain/Modules/Reservations/ReservationHold.cs
- [x] T003 [P] Expose expired-reservation query in `IReservationRepository` and `ReservationRepository` in src/DMGoTravel.Infrastructure/Persistence/Repositories/ReservationRepository.cs

---

## Phase 2: User Story 1 - Cancelación automática y liberación única ≤60s (Priority: P2) 🎯 MVP

**Goal**: Automatically cancel expired `pending` reservations, release tourist/hotel holds once within ≤60 seconds, and audit `reservation.auto_cancelled`.

**Independent Test**: Run `ReservationExpiryTests`.

- [x] T004 [US1] Implement `ProcessExpiredReservationsCommand` with atomic hold release and `reservation.auto_cancelled` audit logging in src/DMGoTravel.Application/Features/Reservations/ExpireReservations/ProcessExpiredReservationsCommand.cs
- [x] T005 [US1] Implement `ReservationExpiryWorker` (`BackgroundService` with 5–60s clamped poll interval) in src/DMGoTravel.Infrastructure/Services/ReservationExpiryWorker.cs
- [x] T006 [US1] Register `ReservationExpiryWorker` hosted service in src/DMGoTravel.Infrastructure/DependencyInjection.cs
- [x] T007 [P] [US1] Verify 15/20m deadline rules in tests/DMGoTravel.Domain.Tests/ReservationExpiryDomainTests.cs
- [x] T008 [P] [US1] Verify single hold release, ≤60s hosted worker SLA, and `reservation.auto_cancelled` audit in tests/DMGoTravel.Api.IntegrationTests/ReservationExpiryTests.cs

---

## Phase 3: User Story 2 - Recuperación ante fallos y preservación de plazos (Priority: P2)

**Goal**: Preserve per-reservation historical deadlines across config updates and isolate/retry transient worker errors safely.

**Independent Test**: Verify worker exception isolation and per-reservation persisted deadlines in `ReservationExpiryWorker.cs` and `ReservationExpiryDomainTests.cs`.

- [x] T009 [US2] Persist immutable per-reservation `PaymentDeadlineAtUtc` and `ValidationDeadlineAtUtc` independent of later config edits in src/DMGoTravel.Domain/Modules/Reservations/Reservation.cs
- [x] T010 [US2] Handle per-cycle exceptions and retry safely without crashing API host in src/DMGoTravel.Infrastructure/Services/ReservationExpiryWorker.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P2)** → **US2 (P2)**.
- All 10 tasks are verified implemented in the current codebase (`10/10` complete).
