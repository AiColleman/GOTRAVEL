# Implementation Plan: Reservas del Cliente (Simple y Compuesta)

**Branch**: `001-reservas` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/001-reservas/spec.md`

## Summary

Implements the complete customer reservation lifecycle inside the DMGOTRAVEL ASP.NET Core 10 Modular Monolith and `frontend-peru-premium` React SPA: atomic creation of simple (tour/package) and composite (tour/package + optional single-room 24h-multiple lodging) reservations in PostgreSQL 16, backend-only `PEN` price calculation with immutable historical snapshots, owner-isolated paginated history (`10/page`, deterministic tie-breaker), idempotent `pending` cancellation with single hold release, and concurrency-safe precedence with payments (`002-pagos`) and automatic expiry (`003-vencimiento`).

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, Entity Framework Core 10.0.1, Npgsql 10.0.3, React Router 7.6, Vite 6.3, Tailwind CSS 4.1

**Storage**: PostgreSQL 16 (tables `reservations`, `reservation_offer_snapshots`, `reservation_lodging_snapshots`, `reservation_holds`, `idempotency_records`, `audit_logs`)

**Testing**: xUnit v3 (`DMGoTravel.Domain.Tests`, `DMGoTravel.ArchitectureTests`, `DMGoTravel.Api.IntegrationTests`), Vitest 5.1, Playwright 1.65, Grafana k6 (`tests/k6/reservations-ac01-ac07.js`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `sa-east-1`) + React SPA (Amazon S3 + CloudFront + AWS WAF, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + React SPA)

**Performance Goals**: Read latency `p95 ≤ 300 ms` (verified `54.34 ms` baseline); zero overselling under 8+ simultaneous last-seat requests (`AC01`, `AC07`)

**Constraints**: Atomic local PostgreSQL transactions (`IUnitOfWork`), optimistic concurrency (`RowVersion`), exclusive 15/20-minute payment deadlines, UTC persistence with Peru local display, `Idempotency-Key` support, RFC 7807 `ProblemDetails`

**Scale/Scope**: Core commercial flow covering `HU-06`, `HU-07`, `HU-10`, `HU-11`, `HU-22` across 4 client HTTP endpoints, 5 domain entities, 4 CQRS commands/queries, and 2 frontend pages

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `DMGoTravel.Domain/Modules/Reservations` has 0 external dependencies (verified by `DMGoTravel.ArchitectureTests`).
- **II. Backend Financial Authority & Historical Integrity**: PASS — `CreateReservationCommand` computes totals exclusively from DB entities via `Money` (`PEN`, 2 decimals) and saves `ReservationOfferSnapshot` + `ReservationLodgingSnapshot`.
- **III. Transactional Concurrency & Zero Overselling**: PASS — `IUnitOfWork` transaction with `RowVersion` concurrency on `TourDeparture` and `RoomInventoryNight`; zero reliance on `IMemoryCache` for availability.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — `Reservation` enforces 15/20m exclusive cuts, blocks cancellation during payment verification, and uses `IdempotencyBehavior` + `ReservationHold` single-release state.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Owner filtering returns `404` on foreign IDs (`CT02_ClientIsolation_ShouldReturnNotFound`); `IAuditWriter` writes fail-closed `AuditLog` entries inside the same transaction.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — UTC storage (`IDateTimeProvider`) with Peru local interpretation.
- **VII. Testability & Spec-Driven Traceability**: PASS — Covered by `DomainSliceTests`, `ReservationExpiryDomainTests`, `MoneyTests`, `SliceEndToEndTests`, `HotelAndLodgingReservationTests`, `ReservationPaymentPrecedenceTests`, `IdempotencySliceTests`, `ContractSliceTests`, `Sprint2QualityAttributeTests`, and `booking-and-checkout-flow.spec.ts`.

## Project Structure

### Documentation (this feature)

```text
specs/001-reservas/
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
├── DMGoTravel.Domain/
│   ├── Common/Money.cs
│   └── Modules/Reservations/
│       ├── CancellationOrigin.cs
│       ├── Reservation.cs
│       ├── ReservationHold.cs
│       ├── ReservationLodgingSnapshot.cs
│       ├── ReservationOfferSnapshot.cs
│       └── ReservationStatus.cs
├── DMGoTravel.Application/
│   ├── Common/Behaviors/
│   │   ├── IdempotencyBehavior.cs
│   │   └── ValidationBehavior.cs
│   ├── Common/Interfaces/
│   │   ├── IReservationRepository.cs
│   │   └── IUnitOfWork.cs
│   └── Features/Reservations/
│       ├── CancelReservation/CancelReservationCommand.cs
│       ├── CreateReservation/CreateReservationCommand.cs
│       ├── Dtos/ReservationDtos.cs
│       ├── GetReservation/GetReservationQuery.cs
│       ├── ListReservations/ListReservationsQuery.cs
│       ├── ReservationDtoFactory.cs
│       └── ReservationMapper.cs
├── DMGoTravel.Infrastructure/
│   └── Persistence/
│       ├── Configurations/ReservationsConfiguration.cs
│       ├── Idempotency/IdempotencyStore.cs
│       └── Repositories/ReservationRepository.cs
└── DMGoTravel.Api/
    ├── Contracts/IdempotencyHeader.cs
    ├── Contracts/Pagination.cs
    ├── Endpoints/ReservationEndpoints.cs
    └── Middlewares/ProblemDetailsMiddleware.cs

frontend-peru-premium/src/
├── api/services.ts
├── pages/ExperienceDetailBookingPage.tsx
└── pages/TravelerAccountPage.tsx

tests/
├── DMGoTravel.Domain.Tests/
│   ├── DomainSliceTests.cs
│   ├── MoneyTests.cs
│   └── ReservationExpiryDomainTests.cs
├── DMGoTravel.ArchitectureTests/CleanArchitectureTests.cs
├── DMGoTravel.Api.IntegrationTests/
│   ├── ContractSliceTests.cs
│   ├── HotelAndLodgingReservationTests.cs
│   ├── IdempotencySliceTests.cs
│   ├── ReservationPaymentAuditTests.cs
│   ├── ReservationPaymentPrecedenceTests.cs
│   ├── SliceEndToEndTests.cs
│   └── Sprint2QualityAttributeTests.cs
└── k6/reservations-ac01-ac07.js
```

**Structure Decision**: Clean Architecture 4-project Modular Monolith backend paired with the `frontend-peru-premium/` React 19 SPA, keeping reservation invariants encapsulated in `DMGoTravel.Domain/Modules/Reservations` and atomic multi-module holds coordinated through `IUnitOfWork`.

## Complexity Tracking

No constitution violations. All gates pass using native PostgreSQL transactions, EF Core optimistic concurrency (`RowVersion`), and MediatR pipeline behaviors.
