---
description: "Task list for implemented feature 009-administracion-reservas"
---

# Tasks: Consulta y Operación Administrativa de Reservas

**Input**: Design documents from `/specs/009-administracion-reservas/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Implement `CancelByAdmin` and `CompleteByAdmin` state-machine guards on `Reservation` in src/DMGoTravel.Domain/Modules/Reservations/Reservation.cs
- [x] T002 [P] Define `IAdminReservationRepository` and implement `AdminReservationRepository` with combined AND filters in src/DMGoTravel.Application/Common/Interfaces/IAdminReservationRepository.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/AdminReservationRepository.cs

---

## Phase 2: User Story 1 - Consulta y filtrado administrativo (Priority: P2) 🎯 MVP

**Goal**: Enable `admin` paginated listing and full operational detail without card secrets.

**Independent Test**: Run `AdminReservationTests.List_ShouldFilterPaginateOrderAndCountReservations`.

- [x] T003 [US1] Implement `ListAdminReservationsQuery`, `GetAdminReservationQuery`, and `AdminReservationDtos` in src/DMGoTravel.Application/Features/AdminReservations/ListAdminReservations/ListAdminReservationsQuery.cs and src/DMGoTravel.Application/Features/AdminReservations/GetAdminReservation/GetAdminReservationQuery.cs
- [x] T004 [US1] Expose `GET /api/v1/admin/reservations` and `GET /api/v1/admin/reservations/{id:guid}` in src/DMGoTravel.Api/Endpoints/AdminReservationEndpoints.cs

---

## Phase 3: User Story 2 - Transiciones administrativas válidas (Priority: P2)

**Goal**: Support atomic `confirmed → cancelled` (before start, mandatory reason, hold release, `RefundCase`, notice, audit) and `confirmed → completed` (after end, explicit confirmation).

**Independent Test**: Run `AdminReservationDomainTests` and `AdminReservationTests`.

- [x] T005 [US2] Implement `CancelAdminReservationCommand` and `CompleteAdminReservationCommand` in src/DMGoTravel.Application/Features/AdminReservations/CancelAdminReservation/CancelAdminReservationCommand.cs and src/DMGoTravel.Application/Features/AdminReservations/CompleteAdminReservation/CompleteAdminReservationCommand.cs
- [x] T006 [US2] Expose `POST /api/v1/admin/reservations/{id:guid}/cancel` and `POST /api/v1/admin/reservations/{id:guid}/complete` in src/DMGoTravel.Api/Endpoints/AdminReservationEndpoints.cs
- [x] T007 [P] [US2] Build admin reservations operations UI in frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx
- [x] T008 [P] [US2] Verify domain transition rules and PostgreSQL integration tests in tests/DMGoTravel.Domain.Tests/AdminReservationDomainTests.cs and tests/DMGoTravel.Api.IntegrationTests/AdminReservationTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P2)** → **US2 (P2)**.
- All 8 tasks are verified implemented in the current codebase (`8/8` complete).
