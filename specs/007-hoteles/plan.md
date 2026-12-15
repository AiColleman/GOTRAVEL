# Implementation Plan: Hoteles, Tipos de Habitación, Inventario y Propuestas

**Branch**: `007-hoteles` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/007-hoteles/spec.md`

## Summary

Implements public hotel exploration, departure-linked lodging proposal discovery, and full administrative management of hotels, free-text services, room types, shared per-night inventory (`RoomInventoryNight` with `RowVersion` concurrency), and lodging proposals across ASP.NET Core 10 Minimal API (`HotelEndpoints.cs`), PostgreSQL 16, and the React SPA (`HotelsAndMobilityPages.tsx` + `AdminCommercialAndGovernance.tsx`).

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql

**Storage**: PostgreSQL 16 (`hotels`, `hotel_services`, `room_types`, `room_inventory_nights`, `lodging_proposals`, `media_assets`, `audit_logs`)

**Testing**: xUnit v3 (`HotelDomainTests`, `HotelAndLodgingReservationTests`), Vitest, Playwright

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `us-east-2`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + React SPA)

**Performance Goals**: Atomic multi-night room-inventory locking with zero negative stock under concurrent composite reservations (`AC07`)

**Constraints**: No standalone hotel booking endpoint; shared night inventory keyed by `(RoomTypeId, StayDate)` with `RowVersion`; `admin` RBAC; `If-Match`/`ETag` optimistic concurrency; UTC persistence with `DateOnly` stay nights in Peru time

**Scale/Scope**: Covers `HU-21`, `HU-23`, `RF17`, `RF20` across 13 HTTP endpoints (3 public + 10 admin), 5 domain entities, and 2 SPA views

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `DMGoTravel.Domain/Modules/Hotels` isolated with zero external dependencies.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Single `BaseRate` in `PEN` (`Money`); existing reservations store immutable `ReservationLodgingSnapshot`.
- **III. Transactional Concurrency & Zero Overselling**: PASS — `RoomInventoryNight` carries `RowVersion` and `QuantityTotal >= QuantityCommitted` invariants checked inside `IUnitOfWork`.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Admin creation/updates support `Idempotency-Key` and `If-Match`.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Admin routes enforce `admin` role, logical deletion (`RN-30`), and fail-closed `AuditLog`.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Stay nights evaluated in Peru local calendar dates (`DateOnly`).
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified in `HotelDomainTests` and `HotelAndLodgingReservationTests`.

## Project Structure

### Documentation (this feature)

```text
specs/007-hoteles/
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
├── DMGoTravel.Domain/Modules/Hotels/
│   ├── Hotel.cs
│   ├── HotelService.cs
│   ├── LodgingProposal.cs
│   ├── RoomInventoryNight.cs
│   └── RoomType.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/IHotelRepository.cs
│   └── Features/Hotels/
│       ├── Admin/AdminHotelHandlers.cs
│       ├── Dtos/HotelDtos.cs
│       └── Public/PublicHotelHandlers.cs
├── DMGoTravel.Infrastructure/Persistence/
│   ├── Configurations/HotelsConfiguration.cs
│   ├── DevelopmentDataSeeder.cs
│   └── Repositories/HotelRepository.cs
└── DMGoTravel.Api/Endpoints/HotelEndpoints.cs

frontend-peru-premium/src/pages/
├── HotelsAndMobilityPages.tsx
└── admin/AdminCommercialAndGovernance.tsx

tests/
├── DMGoTravel.Domain.Tests/HotelDomainTests.cs
└── DMGoTravel.Api.IntegrationTests/HotelAndLodgingReservationTests.cs
```

**Structure Decision**: Modeling `RoomInventoryNight` keyed by `(RoomTypeId, StayDate)` directly in PostgreSQL ensures all lodging proposals referencing the same hotel/room type automatically share stock without duplicating inventory per tour departure.

## Complexity Tracking

No constitution violations.
