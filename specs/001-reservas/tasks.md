---
description: "Task list for implemented feature 001-reservas"
---

# Tasks: Reservas del Cliente (Simple y Compuesta)

**Input**: Design documents from `/specs/001-reservas/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

**Organization**: Tasks are grouped by user story (`US1`–`US5`) and reflect the verified implementation in the current repository.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (`US1`–`US5`)

## Phase 1: Setup (Shared Infrastructure)

- [x] T001 Configure Modular Monolith solution and project references in DMGoTravel.slnx and src/DMGoTravel.Domain/DMGoTravel.Domain.csproj
- [x] T002 Register MediatR, FluentValidation, and pipeline behaviors in src/DMGoTravel.Application/DependencyInjection.cs
- [x] T003 [P] Configure RFC 7807 error middleware and OpenAPI endpoints in src/DMGoTravel.Api/Middlewares/ProblemDetailsMiddleware.cs and src/DMGoTravel.Api/Endpoints/OpenApiEndpoints.cs

---

## Phase 2: Foundational (Blocking Prerequisites)

- [x] T004 Implement `Money` (`PEN`, 2 decimals) value object and `Entity` base class in src/DMGoTravel.Domain/Common/Money.cs and src/DMGoTravel.Domain/Common/Entity.cs
- [x] T005 [P] Implement `IdempotencyBehavior` and PostgreSQL `IdempotencyStore` in src/DMGoTravel.Application/Common/Behaviors/IdempotencyBehavior.cs and src/DMGoTravel.Infrastructure/Persistence/Idempotency/IdempotencyStore.cs
- [x] T006 [P] Define `IReservationRepository`, `IUnitOfWork`, and `IAuditWriter` ports in src/DMGoTravel.Application/Common/Interfaces/IReservationRepository.cs
- [x] T007 Implement `Reservation`, `ReservationStatus`, `CancellationOrigin`, `ReservationHold`, and snapshots in src/DMGoTravel.Domain/Modules/Reservations/Reservation.cs
- [x] T008 Configure EF Core schema, concurrency tokens, and migrations in src/DMGoTravel.Infrastructure/Persistence/Configurations/ReservationsConfiguration.cs and src/DMGoTravel.Infrastructure/Persistence/Migrations/20261111202423_InitialCreate.cs
- [x] T009 Implement `ReservationRepository` with transactional write and paginated query operations in src/DMGoTravel.Infrastructure/Persistence/Repositories/ReservationRepository.cs

**Checkpoint**: Reservation domain, EF Core persistence, idempotency, and audit foundation ready.

---

## Phase 3: User Story 1 - Reservar servicio turístico simple (Priority: P1) 🎯 MVP

**Goal**: Allow verified clients to create a `pending` tour/package reservation with transactional seat locking and zero overselling.

**Independent Test**: Run `SliceEndToEndTests` and `Sprint2QualityAttributeTests.Concurrency_LastTouristSeat_ShouldPreventOverselling`.

- [x] T010 [P] [US1] Implement `CreateReservationCommand`, validator, and seat-hold handler in src/DMGoTravel.Application/Features/Reservations/CreateReservation/CreateReservationCommand.cs
- [x] T011 [P] [US1] Implement `ReservationDtos`, `ReservationMapper`, and `ReservationDtoFactory` in src/DMGoTravel.Application/Features/Reservations/ReservationDtoFactory.cs
- [x] T012 [US1] Expose `POST /api/v1/reservations` endpoint with `Idempotency-Key` in src/DMGoTravel.Api/Endpoints/ReservationEndpoints.cs
- [x] T013 [P] [US1] Verify domain invariants and last-seat concurrency in tests/DMGoTravel.Domain.Tests/DomainSliceTests.cs and tests/DMGoTravel.Api.IntegrationTests/Sprint2QualityAttributeTests.cs

---

## Phase 4: User Story 2 - Agregar alojamiento opcional compuesto (Priority: P1)

**Goal**: Support optional single-room lodging proposals linked to a departure inside the same atomic PostgreSQL transaction.

**Independent Test**: Run `HotelAndLodgingReservationTests.HotelLodgingEndToEnd_ShouldHoldProtectAndReleaseRoomsAtomically`.

- [x] T014 [P] [US2] Implement `ReservationLodgingSnapshot` and room-night holds in src/DMGoTravel.Domain/Modules/Reservations/ReservationLodgingSnapshot.cs and src/DMGoTravel.Domain/Modules/Reservations/ReservationHold.cs
- [x] T015 [US2] Integrate atomic lodging proposal validation, room-night lock, and rollback on failure in src/DMGoTravel.Application/Features/Reservations/CreateReservation/CreateReservationCommand.cs
- [x] T016 [P] [US2] Build booking UI with optional hotel proposal selector showing capacity vs travelers in frontend-peru-premium/src/pages/ExperienceDetailBookingPage.tsx
- [x] T017 [P] [US2] Verify atomic composite booking and rollback in tests/DMGoTravel.Api.IntegrationTests/HotelAndLodgingReservationTests.cs

---

## Phase 5: User Story 3 - Precio oficial e histórico en PEN (Priority: P1)

**Goal**: Compute official `PEN` totals solely in backend and preserve immutable snapshots across catalog/schedule updates.

**Independent Test**: Run `MoneyTests` and `ContractSliceTests.CT07_PaginationAndMoney_ShouldMatchContract`.

- [x] T018 [P] [US3] Implement immutable `ReservationOfferSnapshot` and `Money` pricing calculation in src/DMGoTravel.Domain/Modules/Reservations/ReservationOfferSnapshot.cs
- [x] T019 [US3] Enforce backend-only price resolution ignoring client amounts and persisting 15/20m deadlines in src/DMGoTravel.Application/Features/Reservations/CreateReservation/CreateReservationCommand.cs
- [x] T020 [P] [US3] Verify `PEN` precision, deadline rules, and contract money formatting in tests/DMGoTravel.Domain.Tests/MoneyTests.cs and tests/DMGoTravel.Api.IntegrationTests/ContractSliceTests.cs

---

## Phase 6: User Story 4 - Historial y detalle propio aislado (Priority: P1)

**Goal**: Provide paginated (`10/page`) owner-only reservation history and detail with deterministic ordering and strict isolation.

**Independent Test**: Run `ContractSliceTests.CT02_ClientIsolation_ShouldReturnNotFound` and `CT07_PaginationAndMoney_ShouldMatchContract`.

- [x] T021 [P] [US4] Implement `ListReservationsQuery` with 10/page pagination, descending creation/number ordering, and empty/invalid page rules in src/DMGoTravel.Application/Features/Reservations/ListReservations/ListReservationsQuery.cs
- [x] T022 [P] [US4] Implement `GetReservationQuery` with strict owner isolation (`404` on foreign ID) in src/DMGoTravel.Application/Features/Reservations/GetReservation/GetReservationQuery.cs
- [x] T023 [US4] Expose `GET /api/v1/reservations` and `GET /api/v1/reservations/{id:guid}` in src/DMGoTravel.Api/Endpoints/ReservationEndpoints.cs
- [x] T024 [P] [US4] Build traveler reservation history and detail views in frontend-peru-premium/src/pages/TravelerAccountPage.tsx

---

## Phase 7: User Story 5 - Cancelación propia pendiente e idempotente (Priority: P1)

**Goal**: Allow owners to cancel `pending` reservations (outside payment verification), releasing holds exactly once with deterministic cancel-vs-payment precedence.

**Independent Test**: Run `ReservationPaymentPrecedenceTests` and `IdempotencySliceTests`.

- [x] T025 [US5] Implement `CancelReservationCommand` enforcing owner check, payment-verification lock, single hold release, and fail-closed audit in src/DMGoTravel.Application/Features/Reservations/CancelReservation/CancelReservationCommand.cs
- [x] T026 [US5] Expose `POST /api/v1/reservations/{id:guid}/cancel` with `Idempotency-Key` in src/DMGoTravel.Api/Endpoints/ReservationEndpoints.cs
- [x] T027 [P] [US5] Verify idempotent cancel replay, cancel/payment race precedence, and audit rollback in tests/DMGoTravel.Api.IntegrationTests/ReservationPaymentPrecedenceTests.cs, tests/DMGoTravel.Api.IntegrationTests/IdempotencySliceTests.cs, and tests/DMGoTravel.Api.IntegrationTests/ReservationPaymentAuditTests.cs

---

## Phase 8: Polish & Cross-Cutting Concerns

- [x] T028 [P] Verify Clean Architecture boundaries in tests/DMGoTravel.ArchitectureTests/CleanArchitectureTests.cs
- [x] T029 [P] Verify end-to-end SPA booking flow in frontend-peru-premium/e2e/booking-and-checkout-flow.spec.ts
- [x] T030 [P] Maintain k6 concurrency/load script in tests/k6/reservations-ac01-ac07.js

---

## Dependencies & Execution Order

- **Setup (Phase 1)** → **Foundational (Phase 2)** → **US1 (P1)** → **US2–US5 (P1)** → **Polish (Phase 8)**.
- All 30 tasks are verified implemented in the current codebase (`30/30` complete).
