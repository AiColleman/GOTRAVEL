---
description: "Task list for implemented feature 006-catalogo"
---

# Tasks: Catálogo Turístico Público y Administrativo (Tours y Paquetes)

**Input**: Design documents from `/specs/006-catalogo/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Model `Offer`, `OfferType`, `DurationUnit`, `OfferItineraryDay`, and `TourDeparture` in src/DMGoTravel.Domain/Modules/Catalog/Offer.cs and src/DMGoTravel.Domain/Modules/Catalog/TourDeparture.cs
- [x] T002 [P] Configure EF Core catalog tables, unique partial indexes, and `OfferRepository` in src/DMGoTravel.Infrastructure/Persistence/Configurations/CatalogConfiguration.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/OfferRepository.cs
- [x] T003 [P] Implement `CachedOfferRepository` Decorator and `MemoryCacheInvalidator` in src/DMGoTravel.Infrastructure/Persistence/Caching/CatalogCachingDecorators.cs

---

## Phase 2: User Story 1 & 2 - Catálogo público, filtros y detalle (Priority: P1) 🎯 MVP

**Goal**: Serve anonymous alphabetically sorted Tours & Packages with combinable filters, complete detail, gallery, itinerary, and departures.

**Independent Test**: Run `AdminCatalogAndMobilityTests`, `Sprint2QualityAttributeTests`, and `baseline-ac01.js`.

- [x] T004 [US1] Implement `ListCatalogQuery`, `GetCatalogOfferQuery`, `CatalogMapper`, and `CatalogDtos` in src/DMGoTravel.Application/Features/Catalog/ListCatalog/ListCatalogQuery.cs and src/DMGoTravel.Application/Features/Catalog/GetCatalogOffer/GetCatalogOfferQuery.cs
- [x] T005 [US1] Expose anonymous `GET /api/v1/catalog/{type}` and `GET /api/v1/catalog/{type}/{id:guid}` in src/DMGoTravel.Api/Endpoints/CatalogEndpoints.cs
- [x] T006 [P] [US2] Build public Tours/Packages landing, filterable catalog, and full detail views in frontend-peru-premium/src/pages/HomePage.tsx, frontend-peru-premium/src/pages/ExperiencesCatalogPage.tsx, and frontend-peru-premium/src/pages/ExperienceDetailBookingPage.tsx

---

## Phase 3: User Story 3 & 4 - Administración de ofertas, precios, itinerarios, salidas y baja (Priority: P2)

**Goal**: Provide `admin` lifecycle for offers, optional discounts, day-by-day itineraries, departures, capacity protection, and audit logging.

**Independent Test**: Run `CatalogMobilityDomainTests` and `AdminCatalogAndMobilityTests`.

- [x] T007 [US3] Implement `AdminCatalogHandlers` and `AdminCatalogDtos` enforcing completeness, uniqueness, discounts, capacity/itinerary/schedule protection, cache invalidation, and auditing in src/DMGoTravel.Application/Features/AdminCatalog/AdminCatalogHandlers.cs
- [x] T008 [US4] Expose `/api/v1/admin/catalog/{type}` endpoints with `If-Match`/`Idempotency-Key` in src/DMGoTravel.Api/Endpoints/AdminCatalogEndpoints.cs
- [x] T009 [P] [US3] Build admin catalog management UI in frontend-peru-premium/src/pages/admin/AdminCommercialAndGovernance.tsx
- [x] T010 [P] [US3] Verify domain rules, integration CRUD/protection, and k6 performance in tests/DMGoTravel.Domain.Tests/CatalogMobilityDomainTests.cs, tests/DMGoTravel.Api.IntegrationTests/AdminCatalogAndMobilityTests.cs, and tests/k6/baseline-ac01.js

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **Phase 2 (US1/US2 P1)** → **Phase 3 (US3/US4 P2)**.
- All 10 tasks are verified implemented in the current codebase (`10/10` complete).
