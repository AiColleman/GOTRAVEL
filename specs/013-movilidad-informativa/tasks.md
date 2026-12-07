---
description: "Task list for implemented feature 013-movilidad-informativa"
---

# Tasks: Movilidad Informativa en Landing y Administración

**Input**: Design documents from `/specs/013-movilidad-informativa/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Model `MobilityItem` domain aggregate with activation completeness and single-image metadata in src/DMGoTravel.Domain/Modules/Mobility/MobilityItem.cs
- [x] T002 [P] Configure EF Core schema, migration, `MobilityRepository`, and `CachedMobilityRepository` Decorator in src/DMGoTravel.Infrastructure/Persistence/Configurations/MobilityConfiguration.cs, src/DMGoTravel.Infrastructure/Persistence/Migrations/20261123212113_AddMobilityCategory.cs, and src/DMGoTravel.Infrastructure/Persistence/Caching/CatalogCachingDecorators.cs

---

## Phase 2: User Story 1 - Sección informativa pública en landing (Priority: P2) 🎯 MVP

**Goal**: Serve active mobility categories alphabetically to anonymous visitors and hide the section/link when zero active categories exist.

**Independent Test**: Run `AdminCatalogAndMobilityTests` and `load-2000vu.js`.

- [x] T003 [US1] Implement `ListPublicMobilityQuery` and `MobilityDtos` in src/DMGoTravel.Application/Features/Mobility/ListPublicMobility/ListPublicMobilityQuery.cs
- [x] T004 [US1] Expose anonymous `GET /api/v1/mobility` in src/DMGoTravel.Api/Endpoints/MobilityEndpoints.cs
- [x] T005 [P] [US1] Render conditional «Movilidad» landing section and cards (hidden when empty, no prices/booking) in frontend-peru-premium/src/pages/HomePage.tsx and frontend-peru-premium/src/pages/HotelsAndMobilityPages.tsx

---

## Phase 3: User Story 2 - Administración de Movilidad (Priority: P2)

**Goal**: Enable `admin` CRUD, activation/deactivation, active-name uniqueness, single main image replacement, cache invalidation, and audit logging.

**Independent Test**: Run `CatalogMobilityDomainTests` and `AdminCatalogAndMobilityTests`.

- [x] T006 [US2] Implement `AdminMobilityHandlers` enforcing inactive-on-create, activation completeness, active uniqueness, and fail-closed auditing in src/DMGoTravel.Application/Features/Mobility/Admin/AdminMobilityHandlers.cs
- [x] T007 [US2] Expose `/api/v1/admin/mobility` endpoints in src/DMGoTravel.Api/Endpoints/MobilityEndpoints.cs and single image upload in src/DMGoTravel.Api/Endpoints/MediaEndpoints.cs
- [x] T008 [P] [US2] Build admin mobility management UI and verify domain/integration tests in frontend-peru-premium/src/pages/admin/AdminCommercialAndGovernance.tsx, tests/DMGoTravel.Domain.Tests/CatalogMobilityDomainTests.cs, and tests/DMGoTravel.Api.IntegrationTests/AdminCatalogAndMobilityTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P2)** → **US2 (P2)**.
- All 8 tasks are verified implemented in the current codebase (`8/8` complete).
