---
description: "Task list for implemented feature 007-hoteles"
---

# Tasks: Hoteles, Tipos de Habitación, Inventario y Propuestas de Alojamiento

**Input**: Design documents from `/specs/007-hoteles/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Model `Hotel`, `HotelService`, `RoomType`, `RoomInventoryNight`, and `LodgingProposal` in src/DMGoTravel.Domain/Modules/Hotels/Hotel.cs, src/DMGoTravel.Domain/Modules/Hotels/RoomType.cs, src/DMGoTravel.Domain/Modules/Hotels/RoomInventoryNight.cs, and src/DMGoTravel.Domain/Modules/Hotels/LodgingProposal.cs
- [x] T002 [P] Configure EF Core schema, composite night key, and `HotelRepository` in src/DMGoTravel.Infrastructure/Persistence/Configurations/HotelsConfiguration.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/HotelRepository.cs

---

## Phase 2: User Story 1 - Catálogo público de Hoteles y propuestas por salida (Priority: P1) 🎯 MVP

**Goal**: Serve anonymous alphabetical hotel catalog, detail, and departure-linked lodging proposals.

**Independent Test**: Run `HotelAndLodgingReservationTests`.

- [x] T003 [US1] Implement `PublicHotelHandlers` and `HotelDtos` in src/DMGoTravel.Application/Features/Hotels/Public/PublicHotelHandlers.cs and src/DMGoTravel.Application/Features/Hotels/Dtos/HotelDtos.cs
- [x] T004 [US1] Expose `GET /api/v1/hotels`, `GET /api/v1/hotels/{id:guid}`, and `GET /api/v1/departures/{departureId:guid}/lodging` in src/DMGoTravel.Api/Endpoints/HotelEndpoints.cs
- [x] T005 [P] [US1] Build public hotels showcase and detail UI in frontend-peru-premium/src/pages/HotelsAndMobilityPages.tsx

---

## Phase 3: User Story 2 - Administración de hoteles, habitaciones, inventario y propuestas (Priority: P2)

**Goal**: Provide `admin` lifecycle for hotels, free-text services, room types, shared per-night inventory, and departure proposals with commitment protection and audit logging.

**Independent Test**: Run `HotelDomainTests` and `HotelAndLodgingReservationTests`.

- [x] T006 [US2] Implement `AdminHotelHandlers` enforcing activation completeness, uniqueness, commitment-safe inventory updates, and auditing in src/DMGoTravel.Application/Features/Hotels/Admin/AdminHotelHandlers.cs
- [x] T007 [US2] Expose `/api/v1/admin/hotels`, `/api/v1/admin/room-types/{id}/inventory`, and `/api/v1/admin/lodging-proposals` in src/DMGoTravel.Api/Endpoints/HotelEndpoints.cs
- [x] T008 [P] [US2] Build admin hotel/room/inventory/proposal management UI in frontend-peru-premium/src/pages/admin/AdminCommercialAndGovernance.tsx
- [x] T009 [P] [US2] Verify hotel domain invariants and end-to-end atomic lodging holds/protection in tests/DMGoTravel.Domain.Tests/HotelDomainTests.cs and tests/DMGoTravel.Api.IntegrationTests/HotelAndLodgingReservationTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P1)** → **US2 (P2)**.
- All 9 tasks are verified implemented in the current codebase (`9/9` complete).
